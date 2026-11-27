namespace HelpDesk.API.Features.Tickets.Contracts;

public class UpdateTicketStatusDto
{
    public TicketStatus? Status { get; set; } = null;
}
