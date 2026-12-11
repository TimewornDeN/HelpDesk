using FluentValidation;
using HelpDesk.API.Features.Comments.Contracts;

namespace HelpDesk.API.Features.Comments.Validators;

public class CreateCommentValidator : AbstractValidator<CreateCommentDto>
{
    public CreateCommentValidator()
    {
        RuleFor(x => x.Author)
            .NotEmpty()
            .WithMessage("Author is required.")
            .MaximumLength(100)
            .WithMessage("Author must not exceed 100 characters.");

        RuleFor(x => x.Text)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Text is required.")
            .MaximumLength(2000)
            .WithMessage("Text must not exceed 2000 characters.");
    }
}
