using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TicketTracker.Api.Dtos;

namespace TicketTracker.Tests;

public class AuthTests : ApiTestBase
{
    private static readonly object ValidUpdate = new { title = "x", status = "open", priority = "low" };

    public static TheoryData<string, string, object?> WriteRequests => new()
    {
        { "POST", Tickets, new { title = "x" } },
        { "POST", Tickets, new { title = "" } }, // also invalid: the 401 must come first
        { "PUT", $"{Tickets}/1", ValidUpdate },
        { "DELETE", $"{Tickets}/1", null } // the ticket does not exist: the 401 must come first
    };

    [Theory]
    [MemberData(nameof(WriteRequests))]
    public async Task Writes_NeedAToken(string method, string url, object? body)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TicketApiFactory.Json);
        }

        var response = await Anonymous.SendAsync(request);

        await AssertProblem(response, 401);
        Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Reads_ArePublic()
    {
        Assert.Equal(HttpStatusCode.OK, (await Anonymous.GetAsync(Tickets)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Anonymous.GetAsync($"{Tickets}/summary")).StatusCode);
    }

    [Fact]
    public async Task Writes_RejectTokensThatAreNotValid()
    {
        var tokens = new[]
        {
            "not-a-jwt",
            MakeToken(TicketApiFactory.JwtSecret, DateTime.UtcNow.AddMinutes(-1)), // expired
            MakeToken("another-secret-that-is-also-long-enough-123", DateTime.UtcNow.AddHours(1)) // wrong signature
        };

        foreach (var token in tokens)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, Tickets)
            {
                Content = JsonContent.Create(new { title = "x" }),
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
            };
            await AssertProblem(await Anonymous.SendAsync(request), 401);
        }
    }

    [Fact]
    public async Task Writes_AcceptAFreshToken()
    {
        var token = MakeToken(TicketApiFactory.JwtSecret, DateTime.UtcNow.AddHours(1));
        var request = new HttpRequestMessage(HttpMethod.Post, Tickets)
        {
            Content = JsonContent.Create(new { title = "x" }),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
        };

        Assert.Equal(HttpStatusCode.Created, (await Anonymous.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsATokenThatWorks()
    {
        var login = await Login(TicketApiFactory.Username, TicketApiFactory.Password);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await Read<TokenResponse>(login);
        Assert.Equal("bearer", token.TokenType);

        var request = new HttpRequestMessage(HttpMethod.Post, Tickets)
        {
            Content = JsonContent.Create(new { title = "With a token" }),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken) }
        };
        Assert.Equal(HttpStatusCode.Created, (await Anonymous.SendAsync(request)).StatusCode);
    }

    [Theory]
    [InlineData("tester", "wrong-password")]
    [InlineData("someone-else", "test-password")]
    [InlineData("é", "test-password")] // non-ASCII input must not crash the comparison
    public async Task Login_RejectsWrongCredentials(string username, string password)
    {
        var problem = await AssertProblem(await Login(username, password), 401);

        // The same message for a wrong username and a wrong password.
        Assert.Equal("Incorrect username or password", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_RequiresBothFields()
    {
        var response = await Anonymous.PostAsJsonAsync("/api/auth/login", new { username = "tester" });

        var problem = await AssertProblem(response, 400);
        Assert.Contains("password", ErrorFields(problem));
    }

    private Task<HttpResponseMessage> Login(string username, string password) =>
        Anonymous.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest { Username = username, Password = password }, TicketApiFactory.Json);

    private static string MakeToken(string secret, DateTime expires) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", TicketApiFactory.Username)]),
            Issuer = "ticket-tracker",
            Audience = "ticket-tracker-web",
            NotBefore = expires.AddHours(-2),
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
        });
}
