using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public class UpdateTicketStatusResult
{
    public UpdateTicketStatusOutcome Outcome { get; init; }

    public ReturnTicketDto? Ticket { get; init; }

    public TicketStatus? From { get; init; }

    public TicketStatus? To { get; init; }

    public IReadOnlySet<TicketStatus>? AvailableTransitions { get; init; }

    private UpdateTicketStatusResult() { }

    public static UpdateTicketStatusResult StatusSuccessfullyUpdated(ReturnTicketDto ticket) => new()
    {
        Outcome = UpdateTicketStatusOutcome.StatusSuccessfullyUpdated,
        Ticket = ticket
    };

    public static UpdateTicketStatusResult TicketNotFound() => new()
    {
        Outcome = UpdateTicketStatusOutcome.TicketNotFound
    };

    public static UpdateTicketStatusResult InvalidStatusTransition(
        TicketStatus from, TicketStatus to, IReadOnlySet<TicketStatus> allowed) => new()
    {
        Outcome = UpdateTicketStatusOutcome.InvalidStatusTransition,
        From = from,
        To = to,
        AvailableTransitions = allowed
    };

    public static UpdateTicketStatusResult ConcurrentModification() => new()
    {
        Outcome = UpdateTicketStatusOutcome.ConcurrentModification
    };
}
