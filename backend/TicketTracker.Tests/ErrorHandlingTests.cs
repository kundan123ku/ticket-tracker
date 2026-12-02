using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketTracker.Api.Dtos;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Tests;

public class ErrorHandlingTests : ApiTestBase
{
    [Fact]
    public async Task UnknownUrls_ReturnAProblem404()
    {
        await AssertProblem(await Client.GetAsync("/api/nothing-here"), 404);
    }

    [Fact]
    public async Task WrongMethods_ReturnAProblem405()
    {
        var response = await Client.PatchAsync($"{Tickets}/1", new StringContent("{}"));

        await AssertProblem(response, 405);
    }

    [Fact]
    public async Task UnexpectedExceptions_ReturnAProblem500WithoutDetails()
    {
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddScoped<ITicketService, BrokenTicketService>()));
        using var client = factory.CreateClient();

        var request = new HttpRequestMessage(HttpMethod.Get, Tickets);
        request.Headers.Add("Origin", "http://localhost:5173");
        var response = await client.SendAsync(request);

        await AssertProblem(response, 500);
        Assert.DoesNotContain("secret internal detail", await response.Content.ReadAsStringAsync());
        // The browser may read the error, so the CORS header must be there on a 500 too.
        Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_AllowsTheFrontendOriginOnly()
    {
        var allowed = await Preflight("http://localhost:5173");
        var other = await Preflight("http://evil.example");

        Assert.Equal("http://localhost:5173", allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(other.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("Auth:Username")]
    [InlineData("Auth:PasswordHash")]
    [InlineData("Jwt:Secret")]
    public void TheApp_RefusesToStartWithoutLoginSettings(string missingSetting)
    {
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { [missingSetting] = "" })));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public void TheApp_RefusesAShortJwtSecret()
    {
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = "too-short" })));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    private Task<HttpResponseMessage> Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, Tickets);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return Anonymous.SendAsync(request);
    }

    // A service that always fails, to see what the client gets when something unexpected happens.
    private class BrokenTicketService : ITicketService
    {
        private static InvalidOperationException Fail() => new("secret internal detail");

        public Task<PagedResponse<TicketResponse>> ListAsync(TicketStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw Fail();
        public Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken ct) => throw Fail();
        public Task<TicketResponse?> GetAsync(int id, CancellationToken ct) => throw Fail();
        public Task<TicketResponse> CreateAsync(CreateTicketRequest request, CancellationToken ct) => throw Fail();
        public Task<TicketResponse?> UpdateAsync(int id, UpdateTicketRequest request, CancellationToken ct) => throw Fail();
        public Task<bool> DeleteAsync(int id, CancellationToken ct) => throw Fail();
    }
}
