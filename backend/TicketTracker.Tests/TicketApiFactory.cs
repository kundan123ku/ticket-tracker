using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using TicketTracker.Api.Data;

namespace TicketTracker.Tests;

// Starts the real API in memory, with its own empty database. Each test creates one.
//
// By default the database is a SQLite file. If the TEST_SQLSERVER environment variable holds
// a SQL Server connection string, a temporary SQL Server database is created and migrated.
public class TicketApiFactory : WebApplicationFactory<Program>
{
    public const string Username = "tester";
    public const string Password = "test-password";
    public const string JwtSecret = "test-secret-that-is-long-enough-0123456789";

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private readonly string? _sqlServer = Environment.GetEnvironmentVariable("TEST_SQLSERVER");
    private readonly string _sqliteFile = Path.Combine(Path.GetTempPath(), $"tickets-{Guid.NewGuid():N}.db");

    // A fake clock lets the tests control "now" instead of sleeping.
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Auth:Username"] = Username,
            ["Auth:PasswordHash"] = new PasswordHasher<string>().HashPassword(Username, Password),
            ["Jwt:Secret"] = JwtSecret
        };

        if (_sqlServer is null)
        {
            settings["Database:Provider"] = "Sqlite";
            settings["ConnectionStrings:Default"] = $"Data Source={_sqliteFile}";
        }
        else
        {
            var connection = new SqlConnectionStringBuilder(_sqlServer) { InitialCatalog = $"TicketTests_{Guid.NewGuid():N}" };
            settings["Database:Provider"] = "SqlServer";
            settings["Database:MigrateOnStart"] = "true";
            settings["ConnectionStrings:Default"] = connection.ConnectionString;
        }

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
        builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock)));
    }

    // Not a Dispose override: WebApplicationFactory.Dispose() calls DisposeAsync(), which calls
    // Dispose(bool) again, so cleanup code in an override would run twice.
    public void DisposeAndCleanUp()
    {
        if (_sqlServer is not null)
        {
            using var scope = Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<TicketDbContext>().Database.EnsureDeleted();
        }

        Dispose();

        if (_sqlServer is null)
        {
            SqliteConnection.ClearAllPools(); // release the file before deleting it
            File.Delete(_sqliteFile);
        }
    }
}
