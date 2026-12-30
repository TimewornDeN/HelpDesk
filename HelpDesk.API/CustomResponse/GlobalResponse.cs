using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.CustomResponse;

public static class GlobalResponse
{
    public static ActionResult ValidationInvalidResult(this ControllerBase controller, ValidationResult validationResult)
    {
        foreach (var error in validationResult.Errors)
        {
            controller.ModelState.AddModelError(
                error.PropertyName,
                error.ErrorMessage);
        }

        return controller.ValidationProblem(controller.ModelState);
    }

    public static ActionResult IfMatchIsMissing(this ControllerBase controller)
        => controller.Problem(
            title: "If-Match is missing",
            detail: "The If-Match header is required.",
            statusCode: StatusCodes.Status428PreconditionRequired);
}