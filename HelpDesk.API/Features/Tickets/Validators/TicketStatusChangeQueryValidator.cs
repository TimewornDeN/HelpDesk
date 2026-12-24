using FluentValidation;

namespace HelpDesk.API.Features.Tickets.Validators;

public class TicketStatusChangeQueryValidator : AbstractValidator<TicketStatusChangeQuery>
{
    public TicketStatusChangeQueryValidator()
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
    }
}
