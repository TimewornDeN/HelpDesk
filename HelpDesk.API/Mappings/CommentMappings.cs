using HelpDesk.API.Features.Comments;
using HelpDesk.API.Features.Comments.Contracts;
using System.Linq.Expressions;

namespace HelpDesk.API.Mappings;

public static class CommentMappings
{
    public static readonly Expression<Func<Comment, ReturnCommentDto>>
        MapToReturnCommentDtoExpression = c => new ReturnCommentDto
        {
            Id = c.Id,
            TicketId = c.TicketId,
            Author = c.Author,
            Text = c.Text,
            CreatedAt = c.CreatedAt
        };

    public static readonly Func<Comment, ReturnCommentDto> MapToReturnCommentDto = MapToReturnCommentDtoExpression.Compile();
}
