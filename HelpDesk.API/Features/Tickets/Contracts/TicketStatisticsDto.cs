namespace HelpDesk.API.Features.Tickets.Contracts;

public class TicketStatisticsDto
{
    public int CommentsCount { get; set; }

    public int StatusChangesCount { get; set; }
}
