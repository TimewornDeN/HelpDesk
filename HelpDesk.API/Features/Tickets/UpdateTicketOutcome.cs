namespace HelpDesk.API.Features.Tickets;

public enum UpdateTicketOutcome
{
    SuccessfullyUpdated,
    TicketNotFound,
    TicketStatusIsClosed,
    PreconditionFailed,
    ConcurrentModification
}
