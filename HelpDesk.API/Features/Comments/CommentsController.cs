using FluentValidation;
using FluentValidation.Results;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.Features.Comments;

[ApiController]
[Route("api/tickets/{ticketId:guid}/comments")]
public class CommentsController(ICommentService commentService) : ControllerBase
{
    private readonly ICommentService _commentService = commentService;

    private ActionResult ValidationInvalidResult(ValidationResult validationResult)
    {
        foreach (ValidationFailure error in validationResult.Errors)
        {
            ModelState.AddModelError(
                error.PropertyName,
                error.ErrorMessage);
        }
        return ValidationProblem(ModelState);
    }

    [HttpPost]
    [ProducesResponseType<ReturnCommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReturnCommentDto>> CreateComment(
        Guid ticketId, [FromBody] CreateCommentDto createCommentDto, IValidator<CreateCommentDto> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(createCommentDto, cancellationToken);

        if (!validationResult.IsValid)
            return ValidationInvalidResult(validationResult);

        ReturnCommentDto? comment = await _commentService.CreateCommentAsync(ticketId, createCommentDto, cancellationToken);

        return comment is null
            ? NotFound(new ProblemDetails 
            {
                Title = "Ticket not found",
                Status = StatusCodes.Status404NotFound
            })
            : Created($"/api/tickets/{ticketId}/comments", comment);
    }

    [HttpGet]
    [ProducesResponseType<Paginator<ReturnCommentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Paginator<ReturnCommentDto>>> GetComments(
        Guid ticketId, [FromQuery] CommentQuery commentQuery, IValidator<CommentQuery> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(commentQuery, cancellationToken);

        if (!validationResult.IsValid)
            return ValidationInvalidResult(validationResult);

        Paginator<ReturnCommentDto>? comments = await _commentService.GetCommentsAsync(ticketId, commentQuery, cancellationToken);

        return comments is null
            ? NotFound(new ProblemDetails
            {
                Title = "Ticket not found",
                Status = StatusCodes.Status404NotFound
            })
            : comments;
    }

    [HttpDelete("{commentId:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> DeleteComment(
        Guid ticketId, Guid commentId, CancellationToken cancellationToken) 
    {
        DeleteCommentOutcome deleteCommentOutcome = await _commentService.DeleteCommentAsync(ticketId, commentId, cancellationToken);

        return deleteCommentOutcome switch
        {
            DeleteCommentOutcome.CommentSuccessfullyDeleted => NoContent(),
            DeleteCommentOutcome.TicketNotFound => NotFound(new ProblemDetails
            {
                Title = "Ticket not found",
                Status = StatusCodes.Status404NotFound
            }),
            DeleteCommentOutcome.CommentNotFound => NotFound(new ProblemDetails 
            {
                Title = "Comment not found",
                Status = StatusCodes.Status404NotFound
            }),

            _ => throw new InvalidOperationException($"Unexpected outcome: {deleteCommentOutcome}")
        };
    }
}
