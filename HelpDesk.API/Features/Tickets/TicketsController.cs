using FluentValidation;
using FluentValidation.Results;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.Features.Tickets;

[ApiController]
[Route("api/tickets")]
public class TicketsController(ITicketService ticketService) : ControllerBase
{
    private readonly ITicketService _ticketService = ticketService;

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

    [HttpGet("{ticketId:guid}")]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReturnTicketDto>> GetTicketById(
        Guid ticketId, CancellationToken cancellationToken)
    {
        ReturnTicketDto? ticket = await _ticketService.GetTicketByIdAsync(ticketId, cancellationToken);
        return ticket is null ? NotFound() : ticket;
    }

    [HttpPost]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReturnTicketDto>> CreateTicket(
        [FromBody] CreateTicketDto createTicketDto, IValidator<CreateTicketDto> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(createTicketDto, cancellationToken);

        if (!validationResult.IsValid)
            return ValidationInvalidResult(validationResult);

        ReturnTicketDto ticket = await _ticketService.CreateTicketAsync(createTicketDto, cancellationToken);
        return CreatedAtAction(nameof(GetTicketById), new { ticketId = ticket.Id }, ticket);
    }

    [HttpGet]
    [ProducesResponseType<Paginator<ReturnTicketDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Paginator<ReturnTicketDto>>> GetAllTickets(
        [FromQuery] TicketQuery ticketQuery, IValidator<TicketQuery> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(ticketQuery, cancellationToken);

        return validationResult.IsValid
            ? await _ticketService.GetAllTicketsAsync(ticketQuery, cancellationToken)
            : ValidationInvalidResult(validationResult);
    }

    [HttpPatch("{ticketId:guid}/status")]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReturnTicketDto>> UpdateTicketStatus(
        Guid ticketId, [FromBody] UpdateTicketStatusDto updateTicketStatusDto,
        IValidator<UpdateTicketStatusDto> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(updateTicketStatusDto, cancellationToken);

        if (!validationResult.IsValid)
            return ValidationInvalidResult(validationResult);

        UpdateTicketStatusResult updateStatusResult = await _ticketService.UpdateTicketStatusAsync(
            ticketId, updateTicketStatusDto.Status!.Value, cancellationToken);

        return updateStatusResult.Outcome switch
        {
            UpdateTicketStatusOutcome.StatusSuccessfullyUpdated => updateStatusResult.Ticket!,
            UpdateTicketStatusOutcome.TicketNotFound => NotFound(),
            UpdateTicketStatusOutcome.InvalidStatusTransition => Conflict(new ProblemDetails
            {
                Title = "Invalid status transition",
                Detail = $"Cannot change status from '{updateStatusResult.From}' to '{updateStatusResult.To}'",
                Status = StatusCodes.Status409Conflict,
                Extensions =
                {
                    ["availableTransitions"] = updateStatusResult.AvailableTransitions
                }
            }),
            UpdateTicketStatusOutcome.ConcurrentModification => Conflict(new ProblemDetails
            {
                Title = "Concurrent modification",
                Detail = "The ticket was modified by another process. Please refresh and try again.",
                Status = StatusCodes.Status409Conflict
            }),

            _ => throw new InvalidOperationException($"Unexpected outcome: {updateStatusResult.Outcome}")
        };
    }

    [HttpPut("{ticketId:guid}/assignee")]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReturnTicketDto>> UpdateTicketAssigneeEmail(
        Guid ticketId, [FromBody] UpdateTicketAssigneeEmailDto updateTicketAssigneeEmailDto,
        IValidator<UpdateTicketAssigneeEmailDto> validator, CancellationToken cancellationToken) 
    {
        ValidationResult validationResult = await validator.ValidateAsync(updateTicketAssigneeEmailDto, cancellationToken);

        if (!validationResult.IsValid)
            return ValidationInvalidResult(validationResult);

        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await _ticketService.UpdateTicketAssigneeEmailAsync(
            ticketId, updateTicketAssigneeEmailDto.AssigneeEmail!, cancellationToken);

        return updateAssigneeEmailResult.Outcome switch
        {
            UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated => updateAssigneeEmailResult.Ticket!,
            UpdateTicketAssigneeEmailOutcome.TicketNotFound => NotFound(),
            UpdateTicketAssigneeEmailOutcome.AssigneeEmailIsAlreadyFinal => Conflict(new ProblemDetails 
            {
                 Title = "Assignee email is already final",
                 Detail = "The Assignee email cannot be updated as the status is already final",
                 Status = StatusCodes.Status409Conflict
            }),
            UpdateTicketAssigneeEmailOutcome.ConcurrentModification => Conflict(new ProblemDetails 
            {
                Title = "Concurrent modification",
                Detail = "The ticket was modified by another process. Please refresh and try again.",
                Status = StatusCodes.Status409Conflict
            }),

            _ => throw new InvalidOperationException($"Unexpected outcome: {updateAssigneeEmailResult.Outcome}")
        };
    }
}
