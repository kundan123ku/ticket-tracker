using System.Net;
using System.Net.Http.Json;
using TicketTracker.Api.Dtos;
using TicketTracker.Api.Models;

namespace TicketTracker.Tests;

public class TicketTests : ApiTestBase
{
    [Fact]
    public async Task Create_ReturnsCreatedTicketWithLocationHeader()
    {
        var response = await Post(new { title = "  Printer broken  ", priority = "high" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ticket = await Read<TicketResponse>(response);
        Assert.Equal("Printer broken", ticket.Title); // trimmed
        Assert.Equal(TicketStatus.Open, ticket.Status); // new tickets start open
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(Factory.Clock.GetUtcNow().UtcDateTime, ticket.CreatedAt);
        Assert.EndsWith($"{Tickets}/{ticket.Id}", response.Headers.Location!.ToString());

        var fetched = await Read<TicketResponse>(await Client.GetAsync($"{Tickets}/{ticket.Id}"));
        Assert.Equal(ticket, fetched);
    }

    [Fact]
    public async Task Create_UsesTheStatusFromTheRequest()
    {
        var ticket = await Create("Already started", status: "in_progress");

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Create_RejectsAnEmptyTitle(string? title)
    {
        var response = await Post(new { title });

        var problem = await AssertProblem(response, 400);
        Assert.Contains("title", ErrorFields(problem));
    }

    [Fact]
    public async Task Create_RejectsATitleOver120Characters()
    {
        var response = await Post(new { title = new string('a', 121) });

        var problem = await AssertProblem(response, 400);
        Assert.Contains("title", ErrorFields(problem));
    }

    [Fact]
    public async Task Create_AcceptsATitleOfExactly120Characters()
    {
        var response = await Post(new { title = $" {new string('a', 120)} " }); // spaces do not count

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("priority", "urgent")]
    [InlineData("status", "done")]
    [InlineData("id", 5)] // the server owns the id
    [InlineData("created_at", "2020-01-01T00:00:00Z")] // and the timestamps
    public async Task Create_RejectsBadOrUnknownFields(string field, object value)
    {
        var response = await Post(new Dictionary<string, object> { ["title"] = "ok", [field] = value });

        var problem = await AssertProblem(response, 400);
        Assert.Contains(field, ErrorFields(problem));
    }

    [Fact]
    public async Task Get_ReturnsA404ProblemForAMissingTicket()
    {
        var response = await Client.GetAsync($"{Tickets}/999");

        var problem = await AssertProblem(response, 404);
        Assert.Equal("Ticket 999 not found", problem.GetProperty("detail").GetString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("99999999999")] // bigger than an int
    [InlineData("abc")]
    public async Task Get_ReturnsA404ProblemForAnImpossibleId(string id)
    {
        await AssertProblem(await Client.GetAsync($"{Tickets}/{id}"), 404);
    }

    [Fact]
    public async Task Update_ReplacesTheTicketAndMovesUpdatedAt()
    {
        var ticket = await Create("Old title");
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));

        var response = await Put(ticket.Id, new { title = "New title", description = "Fixed", status = "closed", priority = "low" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await Read<TicketResponse>(response);
        Assert.Equal("New title", updated.Title);
        Assert.Equal("Fixed", updated.Description);
        Assert.Equal(TicketStatus.Closed, updated.Status);
        Assert.Equal(TicketPriority.Low, updated.Priority);
        Assert.Equal(ticket.CreatedAt, updated.CreatedAt);
        Assert.Equal(ticket.UpdatedAt.AddMinutes(5), updated.UpdatedAt);
    }

    [Fact]
    public async Task Update_RequiresStatusAndPriority()
    {
        var ticket = await Create("A ticket");

        var problem = await AssertProblem(await Put(ticket.Id, new { title = "x" }), 400);

        Assert.Contains("status", ErrorFields(problem));
        Assert.Contains("priority", ErrorFields(problem));
    }

    [Fact]
    public async Task Update_ReturnsA404ProblemForAMissingTicket()
    {
        var response = await Put(999, new { title = "x", status = "open", priority = "low" });

        await AssertProblem(response, 404);
    }

    [Fact]
    public async Task Delete_RemovesTheTicket()
    {
        var ticket = await Create("To delete");

        var response = await Client.DeleteAsync($"{Tickets}/{ticket.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertProblem(await Client.GetAsync($"{Tickets}/{ticket.Id}"), 404);
        await AssertProblem(await Client.DeleteAsync($"{Tickets}/{ticket.Id}"), 404);
    }

    [Fact]
    public async Task List_CanFilterByStatus()
    {
        await Create("Stays open");
        await Create("Gets closed", status: "closed");
        await Create("Working on it", status: "in_progress");

        var closed = await List("?status=closed");
        var inProgress = await List("?status=in_progress");

        Assert.Equal(["Gets closed"], closed.Items.Select(t => t.Title));
        Assert.Equal(1, closed.TotalCount);
        Assert.Equal(["Working on it"], inProgress.Items.Select(t => t.Title));
    }

    [Fact]
    public async Task List_RejectsAnUnknownStatus()
    {
        var problem = await AssertProblem(await Client.GetAsync($"{Tickets}?status=nope"), 400);

        Assert.Contains("status", ErrorFields(problem));
    }

    [Fact]
    public async Task List_SearchesTheTitleIgnoringCase()
    {
        await Create("Login BUG on mobile");
        await Create("Printer jam");

        var result = await List("?search=bug");

        Assert.Equal(["Login BUG on mobile"], result.Items.Select(t => t.Title));
        Assert.Empty((await List("?search=zzz")).Items);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("[")]
    public async Task List_TreatsWildcardCharactersAsPlainText(string search)
    {
        await Create("50% off [sale] a_b");
        await Create("Plain title");

        var result = await List($"?search={Uri.EscapeDataString(search)}");

        Assert.Equal(["50% off [sale] a_b"], result.Items.Select(t => t.Title));
    }

    [Fact]
    public async Task List_CombinesStatusAndSearch()
    {
        await Create("Login bug", status: "closed");
        await Create("Login bug again");
        await Create("Printer", status: "closed");

        var result = await List("?status=closed&search=login");

        Assert.Equal(["Login bug"], result.Items.Select(t => t.Title));
    }

    [Fact]
    public async Task List_ReturnsPagesNewestFirst()
    {
        for (var i = 1; i <= 5; i++)
        {
            await Create($"Ticket {i}");
            Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var first = await List("?page_size=2");
        var last = await List("?page=3&page_size=2");

        Assert.Equal(["Ticket 5", "Ticket 4"], first.Items.Select(t => t.Title));
        Assert.Equal(["Ticket 1"], last.Items.Select(t => t.Title));
        Assert.Equal((3, 2, 5, 3), (last.Page, last.PageSize, last.TotalCount, last.TotalPages));
    }

    [Fact]
    public async Task List_ReturnsAnEmptyPageWhenThereAreNoTickets()
    {
        var result = await List();

        Assert.Empty(result.Items);
        Assert.Equal((1, 10, 0, 0), (result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=1000001")]
    [InlineData("page_size=0")]
    [InlineData("page_size=101")]
    [InlineData("page=abc")]
    public async Task List_RejectsBadPaging(string query)
    {
        await AssertProblem(await Client.GetAsync($"{Tickets}?{query}"), 400);
    }

    [Fact]
    public async Task Summary_CountsTicketsPerStatusAndPriority()
    {
        await Create("A", priority: "high");
        await Create("B", priority: "high");
        await Create("C", priority: "low", status: "closed");

        var summary = await Read<TicketSummaryResponse>(await Client.GetAsync($"{Tickets}/summary"));

        Assert.Equal(new StatusCounts(Open: 2, InProgress: 0, Closed: 1), summary.ByStatus);
        Assert.Equal(new PriorityCounts(Low: 1, Medium: 0, High: 2), summary.ByPriority);
    }

    [Fact]
    public async Task Summary_IsAllZeroWithoutTickets()
    {
        var summary = await Read<TicketSummaryResponse>(await Client.GetAsync($"{Tickets}/summary"));

        Assert.Equal(new StatusCounts(0, 0, 0), summary.ByStatus);
        Assert.Equal(new PriorityCounts(0, 0, 0), summary.ByPriority);
    }

    [Fact]
    public async Task Json_UsesSnakeCaseNames()
    {
        await Create("Check the wire format", status: "in_progress");

        var json = await ReadJson(await Client.GetAsync(Tickets));

        Assert.Equal(["items", "page", "page_size", "total_count", "total_pages"],
            json.EnumerateObject().Select(p => p.Name));
        var ticket = json.GetProperty("items")[0];
        Assert.Equal("in_progress", ticket.GetProperty("status").GetString());
        Assert.True(ticket.TryGetProperty("created_at", out _));
    }
}
