using FluentValidation;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets.Validators;

public class UpdateTicketStatusValidator : AbstractValidator<UpdateTicketStatusDto>
{
    public UpdateTicketStatusValidator()
    {
        RuleFor(x => x.Status)
            .NotNull()
            .WithMessage("Outcome is required.")
            .IsInEnum()
            .WithMessage("Invalid status value.");
    }   
}
