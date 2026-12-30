namespace HelpDesk.API.Features.Tickets.Contracts;

public class UpdateTicketDto
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public TicketPriority? Priority { get; set; }
}
