namespace HelpDesk.API.Features.Tickets;

public class TicketStatusChange
{
    public Guid Id { get; set; }

    public TicketStatus From { get; set; }

    public TicketStatus To { get; set; }

    public DateTimeOffset ChangedAt { get; set; }


    public Guid TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;
}
