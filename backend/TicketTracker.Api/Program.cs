using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using TicketTracker.Api.Auth;
using TicketTracker.Api.Data;
using TicketTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services
    .AddControllers(options =>
    {
        // Required fields are marked with [Required]; plain "string" does not mean "required".
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options =>
    {
        // The API speaks snake_case: created_at, page_size, in_progress.
        var json = options.JsonSerializerOptions;
        json.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        json.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow; // unknown fields are a 400
    });

// Errors (validation, 404, 401, unexpected exceptions) are all returned as ProblemDetails.
builder.Services.AddProblemDetails();

// --- Database ---------------------------------------------------------------------------
// SQL Server is the real database. "Sqlite" only exists so the app and the tests can run
// on a machine without SQL Server. The settings are read when the context is created, not
// here, so values added later (by the tests) are seen too.
builder.Services.AddDbContext<TicketDbContext>((services, options) =>
{
    var settings = services.GetRequiredService<IConfiguration>();
    var connectionString = settings.GetConnectionString("Default");
    if (settings["Database:Provider"] == "Sqlite")
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlServer(connectionString);
    }
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ITicketService, TicketService>();

// --- Login ------------------------------------------------------------------------------
// ValidateOnStart: the app refuses to start if a login setting is missing.
builder.Services.AddOptions<AuthOptions>().Bind(config.GetSection("Auth")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<JwtOptions>().Bind(config.GetSection("Jwt")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<IPasswordHasher<string>, PasswordHasher<string>>();
builder.Services.AddSingleton<TokenService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
        bearer.TokenValidationParameters = TokenService.ValidationParameters(jwt.Value));
builder.Services.AddAuthorization();

// --- CORS: which websites may call the API from a browser ---------------------------------
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<IConfiguration>((cors, settings) =>
{
    var origins = settings.GetSection("Cors:Origins").Get<string[]>() ?? [];
    cors.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod());
});

// --- Swagger ------------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Ticket Tracker API",
        Version = "v1",
        Description = "Create, list, update and close support tickets. Reading is public; creating, " +
                      "updating and deleting need a token from POST /api/auth/login (use the Authorize button)."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the access_token returned by the login endpoint."
    });
    options.OperationFilter<AuthorizeOperationFilter>();
});

var app = builder.Build();

// Create or update the database when asked to (used by docker compose).
var useSqlite = app.Configuration["Database:Provider"] == "Sqlite";
if (useSqlite || app.Configuration.GetValue<bool>("Database:MigrateOnStart"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TicketDbContext>();
    if (useSqlite)
    {
        db.Database.EnsureCreated(); // the migrations are written for SQL Server
    }
    else
    {
        db.Database.Migrate();
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages(); // gives 401, 404 and 405 a ProblemDetails body too
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).ExcludeFromDescription();
app.MapControllers();

app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
