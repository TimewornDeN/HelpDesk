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
            .Must(status => status is null || Enum.IsDefined(typeof(TicketStatus), status))
            .WithMessage("Invalid status filter option.");

        RuleFor(x => x.Priority)
            .Must(priority => priority is null || Enum.IsDefined(typeof(TicketPriority), priority))
            .WithMessage("Invalid priority filter option.");
    }
}
