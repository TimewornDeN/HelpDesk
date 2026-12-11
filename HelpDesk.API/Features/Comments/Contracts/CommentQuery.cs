namespace HelpDesk.API.Features.Comments.Contracts;

public class CommentQuery
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
