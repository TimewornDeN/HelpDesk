using FluentValidation;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets.Validators;

public class UpdateTicketAssigneeEmailValidator : AbstractValidator<UpdateTicketAssigneeEmailDto>
{
    public UpdateTicketAssigneeEmailValidator()
    {
        RuleFor(x => x.AssigneeEmail)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Assignee email is required.")
            .MaximumLength(254)
            .WithMessage("Assignee email cannot exceed 254 characters.")
            .EmailAddress()
            .WithMessage("Invalid email address.");
    }
}
