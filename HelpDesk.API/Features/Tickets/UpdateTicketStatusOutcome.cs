namespace HelpDesk.API.Features.Tickets;

public enum UpdateTicketStatusOutcome
{
    StatusSuccessfullyUpdated,
    TicketNotFound,
    InvalidStatusTransition,
    ConcurrentModification
}
