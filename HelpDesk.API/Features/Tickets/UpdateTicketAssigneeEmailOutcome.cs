namespace HelpDesk.API.Features.Tickets;

public enum UpdateTicketAssigneeEmailOutcome
{
    AssigneeEmailSuccessfullyUpdated,
    TicketNotFound,
    TicketStatusIsClosed,
    ConcurrentModification
}
