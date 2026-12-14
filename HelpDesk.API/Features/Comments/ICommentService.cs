using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;

namespace HelpDesk.API.Features.Comments;

public interface ICommentService
{
    Task<ReturnCommentDto?> CreateCommentAsync(Guid ticketId, CreateCommentDto createCommentDto, CancellationToken cancellationToken);

    Task<Paginator<ReturnCommentDto>?> GetCommentsAsync(Guid ticketId, CommentQuery commentQuery, CancellationToken cancellationToken);

    Task<DeleteCommentOutcome> DeleteCommentAsync(Guid ticketId, Guid commentId, CancellationToken cancellationToken);
}
