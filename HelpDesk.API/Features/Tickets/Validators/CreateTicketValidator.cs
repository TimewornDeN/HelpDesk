using FluentValidation;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets.Validators
{
    public class CreateTicketValidator : AbstractValidator<CreateTicketDto>
    {
        public CreateTicketValidator() 
        {
            RuleFor(x => x.Title)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Title is required.")
                .MinimumLength(5)
                .WithMessage("Title must be at least 5 characters long.")
                .MaximumLength(100)
                .WithMessage("Title cannot exceed 100 characters.");

            RuleFor(x => x.Description)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Description is required.")
                .MaximumLength(2000)
                .WithMessage("Description cannot exceed 2000 characters.");

            RuleFor(x => x.ReporterEmail)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Reporter email is required.")
                .MaximumLength(254)
                .WithMessage("Reporter email cannot exceed 254 characters.")
                .EmailAddress()
                .WithMessage("Invalid email address.");

            RuleFor(x => x.Priority)
                .NotNull()
                .WithMessage("Priority is required.")
                .IsInEnum()
                .WithMessage("Invalid priority value.");
        }
    }
}
