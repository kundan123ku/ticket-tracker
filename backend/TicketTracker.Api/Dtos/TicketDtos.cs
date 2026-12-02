using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Dtos;

public abstract class TicketInput
{
    private string _title = "";

    // Trimmed as soon as it is set, so " abc " is valid and "   " counts as empty.
    [Required, StringLength(120)]
    public string Title
    {
        get => _title;
        set => _title = value?.Trim() ?? "";
    }

    public string? Description { get; set; }
}

public class CreateTicketRequest : TicketInput
{
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
}

// PUT replaces the whole ticket, so status and priority are required here.
public class UpdateTicketRequest : TicketInput
{
    [Required]
    public TicketStatus? Status { get; set; }

    [Required]
    public TicketPriority? Priority { get; set; }
}

public class TicketListQuery
{
    // Read as text because the URL uses "in_progress", which the built-in enum binding rejects.
    public string? Status { get; set; }
    public string? Search { get; set; }

    [Range(1, 1_000_000)]
    public int Page { get; set; } = 1;

    [FromQuery(Name = "page_size")]
    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
}

public record TicketResponse(
    int Id,
    string Title,
    string Description,
    TicketStatus Status,
    TicketPriority Priority,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TicketResponse From(Ticket t) =>
        new(t.Id, t.Title, t.Description, t.Status, t.Priority, t.CreatedAt, t.UpdatedAt);
}

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public record StatusCounts(int Open, int InProgress, int Closed);

public record PriorityCounts(int Low, int Medium, int High);

public record TicketSummaryResponse(StatusCounts ByStatus, PriorityCounts ByPriority);
