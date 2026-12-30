using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public class UpdateTicketResult
{
    public UpdateTicketOutcome Outcome { get; init; }

    public VersionedResult<ReturnTicketDto>? VersionedResult { get; init; }

    private UpdateTicketResult() { }

    public static UpdateTicketResult SuccessfullyUpdated(VersionedResult<ReturnTicketDto> versionedReturnedTicketResult) => new()
    {
        Outcome = UpdateTicketOutcome.SuccessfullyUpdated,
        VersionedResult = versionedReturnedTicketResult
    };

    public static UpdateTicketResult TicketNotFound() => new()
    {
        Outcome = UpdateTicketOutcome.TicketNotFound
    };

    public static UpdateTicketResult TicketStatusIsClosed() => new()
    {
        Outcome = UpdateTicketOutcome.TicketStatusIsClosed
    };

    public static UpdateTicketResult PreconditionFailed() => new()
    {
        Outcome = UpdateTicketOutcome.PreconditionFailed
    };

    public static UpdateTicketResult ConcurrentModification() => new()
    {
        Outcome = UpdateTicketOutcome.ConcurrentModification
    };
}
