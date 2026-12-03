using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TicketTracker.Api.Dtos;

namespace TicketTracker.Tests;

// Gives every test class a fresh app plus two clients: one logged in, one anonymous.
public abstract class ApiTestBase : IAsyncLifetime
{
    protected const string Tickets = "/api/tickets";

    protected readonly TicketApiFactory Factory = new();
    protected HttpClient Anonymous = null!;
    protected HttpClient Client = null!;

    public async Task InitializeAsync()
    {
        Anonymous = Factory.CreateClient();
        Client = Factory.CreateClient();

        var login = await Anonymous.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Username = TicketApiFactory.Username, Password = TicketApiFactory.Password },
            TicketApiFactory.Json);
        var token = await Read<TokenResponse>(login);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
    }

    public Task DisposeAsync()
    {
        Factory.DisposeAndCleanUp();
        return Task.CompletedTask;
    }

    protected static async Task<T> Read<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(TicketApiFactory.Json))!;

    protected static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    protected Task<HttpResponseMessage> Post(object body, HttpClient? client = null) =>
        (client ?? Client).PostAsJsonAsync(Tickets, body, TicketApiFactory.Json);

    protected Task<HttpResponseMessage> Put(int id, object body, HttpClient? client = null) =>
        (client ?? Client).PutAsJsonAsync($"{Tickets}/{id}", body, TicketApiFactory.Json);

    // Creates a ticket (as the logged-in user) and returns it.
    protected async Task<TicketResponse> Create(string title, string priority = "medium", string status = "open")
    {
        var response = await Post(new { title, priority, status });
        response.EnsureSuccessStatusCode();
        return await Read<TicketResponse>(response);
    }

    protected async Task<PagedResponse<TicketResponse>> List(string query = "")
    {
        var response = await Client.GetAsync($"{Tickets}{query}");
        response.EnsureSuccessStatusCode();
        return await Read<PagedResponse<TicketResponse>>(response);
    }

    // Checks that an error response is a ProblemDetails document and returns it.
    protected static async Task<JsonElement> AssertProblem(HttpResponseMessage response, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadJson(response);
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        return problem;
    }

    // The names of the fields mentioned in a 400 response, lower-cased ("Title" -> "title").
    protected static IEnumerable<string> ErrorFields(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name.TrimStart('$', '.').ToLowerInvariant());
}
