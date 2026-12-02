namespace TicketTracker.Api.Models;

public enum TicketStatus
{
    Open,
    InProgress,
    Closed
}

public enum TicketPriority
{
    Low,
    Medium,
    High
}

public class Ticket
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    // Both are stored in UTC and set by the server (see TicketService).
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
