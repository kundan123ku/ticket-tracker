using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Data;
using TicketTracker.Api.Dtos;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

public class TicketService(TicketDbContext db, TimeProvider clock) : ITicketService
{
    public async Task<PagedResponse<TicketResponse>> ListAsync(
        TicketStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        // Everything below is translated to SQL: filter, count, sort and paging.
        var query = db.Tickets.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(t => EF.Functions.Like(t.Title, pattern, @"\"));
        }

        var totalCount = await query.CountAsync(ct);

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResponse<TicketResponse>(
            tickets.Select(TicketResponse.From).ToList(), page, pageSize, totalCount, totalPages);
    }

    public async Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken ct)
    {
        // GROUP BY runs in the database; only a few (value, count) rows come back.
        var byStatus = await db.Tickets
            .GroupBy(t => t.Status)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, ct);

        var byPriority = await db.Tickets
            .GroupBy(t => t.Priority)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, ct);

        return new TicketSummaryResponse(
            new StatusCounts(
                byStatus.GetValueOrDefault(TicketStatus.Open),
                byStatus.GetValueOrDefault(TicketStatus.InProgress),
                byStatus.GetValueOrDefault(TicketStatus.Closed)),
            new PriorityCounts(
                byPriority.GetValueOrDefault(TicketPriority.Low),
                byPriority.GetValueOrDefault(TicketPriority.Medium),
                byPriority.GetValueOrDefault(TicketPriority.High)));
    }

    public async Task<TicketResponse?> GetAsync(int id, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        return ticket is null ? null : TicketResponse.From(ticket);
    }

    public async Task<TicketResponse> CreateAsync(CreateTicketRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var ticket = new Ticket
        {
            Title = request.Title,
            Description = request.Description ?? "",
            Status = request.Status,
            Priority = request.Priority,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return TicketResponse.From(ticket);
    }

    public async Task<TicketResponse?> UpdateAsync(int id, UpdateTicketRequest request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (ticket is null)
        {
            return null;
        }

        ticket.Title = request.Title;
        ticket.Description = request.Description ?? "";
        ticket.Status = request.Status!.Value;
        ticket.Priority = request.Priority!.Value;
        ticket.UpdatedAt = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        return TicketResponse.From(ticket);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (ticket is null)
        {
            return false;
        }

        db.Tickets.Remove(ticket);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Makes %, _ and [ match themselves instead of acting as LIKE wildcards.
    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
}
