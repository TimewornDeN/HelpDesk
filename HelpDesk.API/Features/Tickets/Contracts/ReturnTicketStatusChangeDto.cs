namespace HelpDesk.API.Features.Tickets.Contracts;

public class ReturnTicketStatusChangeDto
{
    public Guid Id { get; set; }

    public TicketStatus From { get; set; }

    public TicketStatus To { get; set; }

    public DateTimeOffset ChangedAt { get; set; }
}
