using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public class UpdateTicketAssigneeEmailResult
{
    public UpdateTicketAssigneeEmailOutcome Outcome { get; init; }

    public ReturnTicketDto? Ticket { get; init; }

    private UpdateTicketAssigneeEmailResult() { }

    public static UpdateTicketAssigneeEmailResult AssigneeEmailSuccessfullyUpdated(ReturnTicketDto ticket) => new()
    {
        Outcome = UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated,
        Ticket = ticket
    };

    public static UpdateTicketAssigneeEmailResult TicketNotFound() => new()
    {
        Outcome = UpdateTicketAssigneeEmailOutcome.TicketNotFound,
    };

    public static UpdateTicketAssigneeEmailResult AssigneeEmailIsAlreadyFinal() => new()
    {
        Outcome = UpdateTicketAssigneeEmailOutcome.AssigneeEmailIsAlreadyFinal
    };

    public static UpdateTicketAssigneeEmailResult ConcurrentModification() => new()
    {
        Outcome = UpdateTicketAssigneeEmailOutcome.ConcurrentModification
    };
}
