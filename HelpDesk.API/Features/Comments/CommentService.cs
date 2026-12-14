using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Infrastructure.Persistence;
using HelpDesk.API.Mappings;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.API.Features.Comments;

public class CommentService(HelpDeskDbContext context, TimeProvider timeProvider) : ICommentService
{
    private readonly HelpDeskDbContext _context = context;
    private readonly TimeProvider _timeProvider = timeProvider;

    private Task<bool> IsTicketExist(Guid ticketId, CancellationToken cancellationToken)
        => _context.Tickets.AnyAsync(t => t.Id == ticketId, cancellationToken);

    public async Task<ReturnCommentDto?> CreateCommentAsync(Guid ticketId, CreateCommentDto createCommentDto, CancellationToken cancellationToken)
    {
        if (!await IsTicketExist(ticketId, cancellationToken))
        {
            return null;
        }

        Comment createdComment = _context.Comments.Add(new Comment
        {
            Id = Guid.CreateVersion7(),
            Author = createCommentDto.Author,
            Text = createCommentDto.Text,
            CreatedAt = _timeProvider.GetUtcNow(),
            TicketId = ticketId
        }).Entity;

        await _context.SaveChangesAsync(cancellationToken);

        return CommentMappings.MapToReturnCommentDto(createdComment);
    }

    public async Task<Paginator<ReturnCommentDto>?> GetCommentsAsync(Guid ticketId, CommentQuery commentQuery, CancellationToken cancellationToken)
    {
        if (!await IsTicketExist(ticketId, cancellationToken))
        {
            return null;
        }

        IQueryable<Comment> queryable = _context.Comments
            .AsNoTracking()
            .Where(c => c.TicketId == ticketId);

        int totalComments = await queryable.CountAsync(cancellationToken);

        return new Paginator<ReturnCommentDto>
        {
            Items = await queryable
                .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .Skip((commentQuery.Page - 1) * commentQuery.PageSize)
                .Take(commentQuery.PageSize)
                .Select(CommentMappings.MapToReturnCommentDtoExpression)
                .ToListAsync(cancellationToken),
            TotalCount = totalComments,
            Page = commentQuery.Page,
            PageSize = commentQuery.PageSize
        };
    }

    public async Task<DeleteCommentOutcome> DeleteCommentAsync(Guid ticketId, Guid commentId, CancellationToken cancellationToken)
    {
        int count = await _context.Comments
            .Where(c => c.Id == commentId && c.TicketId == ticketId)
            .ExecuteDeleteAsync(cancellationToken);

        if (count > 0)
        {
            return DeleteCommentOutcome.CommentSuccessfullyDeleted;
        }

        if (await IsTicketExist(ticketId, cancellationToken))
        {
            return DeleteCommentOutcome.CommentNotFound;
        }

        return DeleteCommentOutcome.TicketNotFound;
    }
}
