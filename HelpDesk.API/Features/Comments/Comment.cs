using HelpDesk.API.Features.Tickets;

namespace HelpDesk.API.Features.Comments;

public class Comment
{
    public Guid Id { get; set; }

    public string Author { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }


    public Guid TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;
}
