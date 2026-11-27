using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public class UpdateTicketStatusResult
{
    public TicketUpdateStatus Status { get; init; }

    public ReturnTicketDto? Ticket { get; init; }

    public IReadOnlySet<TicketStatus>? AvailableTransitions { get; init; }

    public static UpdateTicketStatusResult Success(ReturnTicketDto ticket)
    {
        return new UpdateTicketStatusResult
        {
            Status = TicketUpdateStatus.StatusSuccessfullyUpdated,
            Ticket = ticket
        };
    }

    public static UpdateTicketStatusResult NotFound()
    {
        return new UpdateTicketStatusResult
        {
            Status = TicketUpdateStatus.TicketNotFound
        };
    }

    public static UpdateTicketStatusResult InvalidTransition(IReadOnlySet<TicketStatus> allowed)
    {
        return new UpdateTicketStatusResult
        {
            Status = TicketUpdateStatus.InvalidStatusTransition,
            AvailableTransitions = allowed
        };
    }

    public static UpdateTicketStatusResult Conflict()
    {
        return new UpdateTicketStatusResult
        {
            Status = TicketUpdateStatus.ConcurrentModification
        };
    }
}
