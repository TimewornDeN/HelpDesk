namespace HelpDesk.API.Features.Tickets.Contracts;

public class CreateTicketDto
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string ReporterEmail { get; set; } = string.Empty;

    public TicketPriority? Priority { get; set; } = null;
}
