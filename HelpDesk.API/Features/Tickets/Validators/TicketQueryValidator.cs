using FluentValidation;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets.Validators;

public class TicketQueryValidator : AbstractValidator<TicketQuery>
{
    public TicketQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThan(0)
            .WithMessage("Page must be greater than 0.")
            .LessThanOrEqualTo(1000)
            .WithMessage("Page must be less than or equal to 1000.");

        RuleFor(x => x.PageSize)
            .GreaterThan(0)
            .WithMessage("PageSize must be greater than 0.")
            .LessThanOrEqualTo(100)
            .WithMessage("PageSize must be less than or equal to 100.");

        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status is not null)
            .WithMessage("Invalid status filter option.");

        RuleFor(x => x.Priority)
            .IsInEnum()
            .When(x => x.Priority is not null)
            .WithMessage("Invalid priority filter option.");

        RuleFor(x => x.Assignee)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(254)
            .WithMessage("Assignee cannot be longer than 254 characters.")
            .EmailAddress()
            .WithMessage("Assignee must be a valid email address.")
            .When(x => x.Assignee is not null);

        RuleFor(x => x.Search)
            .Cascade(CascadeMode.Stop)
            .MinimumLength(2)
            .WithMessage("Search must be at least 2 characters long.")
            .MaximumLength(100)
            .WithMessage("Search cannot be longer than 100 characters.")
            .When(x => x.Search is not null);
    }
}
