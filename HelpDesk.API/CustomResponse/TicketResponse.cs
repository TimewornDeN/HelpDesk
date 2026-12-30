using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.CustomResponse;

public static class TicketResponse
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

    public static ActionResult TicketStatusIsClosed(this ControllerBase controller)
        => controller.Problem(
            title: "Ticket status is closed",
            detail: "The ticket cannot be updated because its status is closed.",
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

    public static ActionResult TicketPreconditionFailed(this ControllerBase controller)
        => controller.Problem(
            title: "Ticket precondition failed",
            detail: "The ticket has changed. Reload it before updating.",
            statusCode: StatusCodes.Status412PreconditionFailed);

    public static ActionResult TicketWithETag(this ControllerBase controller, VersionedResult<ReturnTicketDto> versionedReturnedTicketResult) 
    {
        controller.Response.Headers.ETag = ETagHelper.Generate(versionedReturnedTicketResult.Version);
        return controller.Ok(versionedReturnedTicketResult.Item);
    }
}
