using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.CustomProblemDetails;

public static class ValidationProblemResults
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
}