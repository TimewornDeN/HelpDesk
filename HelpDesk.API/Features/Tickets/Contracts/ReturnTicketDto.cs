using HelpDesk.API.Features.Comments.Contracts;

namespace HelpDesk.API.Features.Tickets.Contracts;

public class ReturnTicketDto
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string ReporterEmail { get; set; } = string.Empty;

    public TicketPriority Priority { get; set; }

    public TicketStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<ReturnCommentDto> Comments { get; set; } = [];
}
