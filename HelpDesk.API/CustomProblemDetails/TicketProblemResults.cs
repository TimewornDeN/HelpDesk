using HelpDesk.API.Features.Tickets;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.CustomProblemDetails;

public static class TicketProblemResults
{
    public static ActionResult TicketNotFound(this ControllerBase controller)
        => controller.Problem(
            title: "Ticket not found",
            detail: "No ticket could be found with this ID.",
            statusCode: StatusCodes.Status404NotFound);

    public static ActionResult TicketConcurrentModification(this ControllerBase controller)
        => controller.Problem(
            title: "Concurrent modification",
            detail: "The ticket was modified by another process. Please refresh and try again.",
            statusCode: StatusCodes.Status409Conflict);

    public static ActionResult TicketAssigneeEmailIsAlreadyFinal(this ControllerBase controller)
        => controller.Problem(
            title: "Assignee email is already final",
            detail: "The Assignee email cannot be updated as the status is already final.",
            statusCode: StatusCodes.Status409Conflict);

    public static ActionResult TicketInvalidStatusTransition(this ControllerBase controller, UpdateTicketStatusResult updateStatusResult)
        => controller.Problem(
            title: "Invalid status transition",
            detail: $"Cannot change status from '{updateStatusResult.From}' to '{updateStatusResult.To}'",
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?>
            {
                ["availableTransitions"] = updateStatusResult.AvailableTransitions
            });
}
