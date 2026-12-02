using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.Dtos;
using TicketTracker.Api.Models;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public class TicketsController(ITicketService tickets) : ControllerBase
{
    // Reading is public. Creating, updating and deleting need a token ([Authorize]).

    [HttpGet]
    public async Task<ActionResult<PagedResponse<TicketResponse>>> List(
        [FromQuery] TicketListQuery query, CancellationToken ct)
    {
        TicketStatus? status = null;
        if (!string.IsNullOrEmpty(query.Status))
        {
            if (!TryParseStatus(query.Status, out var parsed))
            {
                ModelState.AddModelError("status", "Must be one of: open, in_progress, closed.");
                return ValidationProblem(ModelState);
            }
            status = parsed;
        }

        return await tickets.ListAsync(status, query.Search, query.Page, query.PageSize, ct);
    }

    [HttpGet("summary")]
    public Task<TicketSummaryResponse> Summary(CancellationToken ct) => tickets.GetSummaryAsync(ct);

    [HttpGet("{id:int:min(1)}")]
    public async Task<ActionResult<TicketResponse>> Get(int id, CancellationToken ct)
    {
        var ticket = await tickets.GetAsync(id, ct);
        return ticket is null ? NotFoundTicket(id) : ticket;
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<TicketResponse>> Create(CreateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    [HttpPut("{id:int:min(1)}")]
    [Authorize]
    public async Task<ActionResult<TicketResponse>> Update(int id, UpdateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.UpdateAsync(id, request, ct);
        return ticket is null ? NotFoundTicket(id) : ticket;
    }

    [HttpDelete("{id:int:min(1)}")]
    [Authorize]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        return await tickets.DeleteAsync(id, ct) ? NoContent() : NotFoundTicket(id);
    }

    private ObjectResult NotFoundTicket(int id) =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: $"Ticket {id} not found");

    // "in_progress" in the URL and in JSON; the enum member is InProgress.
    private static bool TryParseStatus(string text, out TicketStatus status) =>
        Enum.TryParse(text.Replace("_", ""), ignoreCase: true, out status) && Enum.IsDefined(status);
}
