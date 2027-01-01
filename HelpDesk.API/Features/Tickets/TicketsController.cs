using FluentValidation;
using FluentValidation.Results;
using HelpDesk.API.Common;
using HelpDesk.API.CustomResponse;
using HelpDesk.API.Features.Tickets.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.Features.Tickets;

[ApiController]
[Route("api/tickets")]
public class TicketsController(ITicketService ticketService) : ControllerBase
{
    private readonly ITicketService _ticketService = ticketService;

    private string GetIfMatchOutRequest()
        => Request.Headers.IfMatch.ToString();

    [HttpGet("{ticketId:guid}")]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReturnTicketDto>> GetTicketById(
        Guid ticketId, CancellationToken cancellationToken)
    {
        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await _ticketService.GetTicketByIdAsync(ticketId, cancellationToken);

        return versionedReturnedTicketResult is null
            ? this.TicketNotFound()
            : this.TicketWithETag(versionedReturnedTicketResult);
    }

    [HttpPost]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReturnTicketDto>> CreateTicket(
        [FromBody] CreateTicketDto createTicketDto, IValidator<CreateTicketDto> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(createTicketDto, cancellationToken);

        if (!validationResult.IsValid)
            return this.ValidationInvalidResult(validationResult);

        ReturnTicketDto returnedTicket = await _ticketService.CreateTicketAsync(createTicketDto, cancellationToken);

        return CreatedAtAction(nameof(GetTicketById), new { ticketId = returnedTicket.Id }, returnedTicket);
    }

    [HttpGet]
    [ProducesResponseType<Paginator<TicketListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Paginator<TicketListItemDto>>> GetAllTickets(
        [FromQuery] TicketQuery ticketQuery, IValidator<TicketQuery> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(ticketQuery, cancellationToken);

        return validationResult.IsValid
            ? await _ticketService.GetAllTicketsAsync(ticketQuery, cancellationToken)
            : this.ValidationInvalidResult(validationResult);
    }

    [HttpPut("{ticketId:guid}")]
    [ProducesResponseType<ReturnTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ReturnTicketDto>> UpdateTicket(
        Guid ticketId, [FromBody] UpdateTicketDto updateTicketDto,
        IValidator<UpdateTicketDto> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(updateTicketDto, cancellationToken);

        if (!validationResult.IsValid)
            return this.ValidationInvalidResult(validationResult);

        string ifMatch = GetIfMatchOutRequest();

        if (string.IsNullOrWhiteSpace(ifMatch))
            return this.IfMatchIsMissing();

        UpdateTicketResult updateResult = await _ticketService.UpdateTicketAsync(ticketId, updateTicketDto, ifMatch, cancellationToken);

        return updateResult.Outcome switch
        {
            UpdateTicketOutcome.SuccessfullyUpdated => this.TicketWithETag(updateResult.VersionedResult!),
            UpdateTicketOutcome.TicketNotFound => this.TicketNotFound(),
            UpdateTicketOutcome.TicketStatusIsClosed => this.TicketStatusIsClosed(),
            UpdateTicketOutcome.PreconditionFailed => this.TicketPreconditionFailed(),
            UpdateTicketOutcome.ConcurrentModification => this.TicketConcurrentModification(),

            _ => throw new InvalidOperationException($"Unexpected outcome: {updateResult.Outcome}")
        };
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
            return this.ValidationInvalidResult(validationResult);

        UpdateTicketStatusResult updateStatusResult = await _ticketService.UpdateTicketStatusAsync(
            ticketId, updateTicketStatusDto.Status!.Value, cancellationToken);

        return updateStatusResult.Outcome switch
        {
            UpdateTicketStatusOutcome.StatusSuccessfullyUpdated => updateStatusResult.Ticket!,
            UpdateTicketStatusOutcome.TicketNotFound => this.TicketNotFound(),
            UpdateTicketStatusOutcome.InvalidStatusTransition => this.TicketInvalidStatusTransition(updateStatusResult),
            UpdateTicketStatusOutcome.ConcurrentModification => this.TicketConcurrentModification(),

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
            return this.ValidationInvalidResult(validationResult);

        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await _ticketService.UpdateTicketAssigneeEmailAsync(
            ticketId, updateTicketAssigneeEmailDto.AssigneeEmail!, cancellationToken);

        return updateAssigneeEmailResult.Outcome switch
        {
            UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated => updateAssigneeEmailResult.Ticket!,
            UpdateTicketAssigneeEmailOutcome.TicketNotFound => this.TicketNotFound(),
            UpdateTicketAssigneeEmailOutcome.TicketStatusIsClosed => this.TicketStatusIsClosed(),
            UpdateTicketAssigneeEmailOutcome.ConcurrentModification => this.TicketConcurrentModification(),

            _ => throw new InvalidOperationException($"Unexpected outcome: {updateAssigneeEmailResult.Outcome}")
        };
    }

    [HttpGet("{ticketId:guid}/status-history")]
    [ProducesResponseType<Paginator<ReturnTicketStatusChangeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Paginator<ReturnTicketStatusChangeDto>>> GetAllTicketStatusHistory(
        Guid ticketId, [FromQuery] TicketStatusChangeQuery ticketStatusChangeQuery,
        IValidator<TicketStatusChangeQuery> validator, CancellationToken cancellationToken)
    {
        ValidationResult validationResult = await validator.ValidateAsync(ticketStatusChangeQuery, cancellationToken);

        if (!validationResult.IsValid)
            return this.ValidationInvalidResult(validationResult);

        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await _ticketService.GetAllTicketStatusHistoryAsync(
            ticketId, ticketStatusChangeQuery, cancellationToken);

        return allTicketStatusHistory is null
            ? this.TicketNotFound()
            : allTicketStatusHistory;
    }

    [HttpGet("{ticketId:guid}/statistics")]
    [ProducesResponseType<TicketStatisticsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketStatisticsDto>> GetTicketStatistics(
        Guid ticketId, CancellationToken cancellationToken)
    {
        TicketStatisticsDto? ticketStatistics = await _ticketService.GetTicketStatisticsAsync(ticketId, cancellationToken);

        return ticketStatistics is null
            ? this.TicketNotFound()
            : ticketStatistics;
    }
}
