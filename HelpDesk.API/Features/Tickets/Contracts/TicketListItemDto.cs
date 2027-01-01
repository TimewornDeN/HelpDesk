namespace HelpDesk.API.Features.Tickets.Contracts;

public class TicketListItemDto
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string ReporterEmail { get; set; } = string.Empty;

    public string? AssigneeEmail { get; set; }

    public TicketPriority Priority { get; set; }

    public TicketStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public int CommentsCount { get; set; }

    public int StatusChangesCount { get; set; }
}
