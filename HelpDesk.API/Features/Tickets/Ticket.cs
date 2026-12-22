using HelpDesk.API.Features.Comments;

namespace HelpDesk.API.Features.Tickets;

public class Ticket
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


    public ICollection<Comment> Comments { get; set; } = [];

    public ICollection<TicketStatusChange> TicketStatusChanges { get; set; } = [];


    public uint Version { get; set; }
}
