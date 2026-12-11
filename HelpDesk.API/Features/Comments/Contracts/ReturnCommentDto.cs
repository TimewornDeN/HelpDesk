namespace HelpDesk.API.Features.Comments.Contracts;

public class ReturnCommentDto
{
    public Guid Id { get; set; }

    public Guid TicketId { get; set; }

    public string Author { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
