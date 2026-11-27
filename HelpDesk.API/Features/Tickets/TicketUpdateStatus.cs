namespace HelpDesk.API.Features.Tickets;

public enum TicketUpdateStatus
{
    StatusSuccessfullyUpdated,
    TicketNotFound,
    InvalidStatusTransition,
    ConcurrentModification
}
