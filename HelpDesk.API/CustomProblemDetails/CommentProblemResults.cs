using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.CustomProblemDetails;

public static class CommentProblemResults
{
    public static ActionResult CommentNotFound(this ControllerBase controller)
        => controller.Problem(
            title: "Comment not found",
            detail: "No comment could be found with this ID.",
            statusCode: StatusCodes.Status404NotFound);
}
