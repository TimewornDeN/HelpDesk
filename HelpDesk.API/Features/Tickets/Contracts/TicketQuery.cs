namespace HelpDesk.API.Features.Tickets.Contracts;

public class TicketQuery
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public TicketStatus? Status { get; set; } = null;

    public TicketPriority? Priority { get; set; } = null;
}
