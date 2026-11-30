using FluentValidation;
using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Validation;

public sealed class SaveReviewRequestValidator : AbstractValidator<SaveReviewRequest>
{
    public const int CommentMaxLength = 1000;

    public SaveReviewRequestValidator()
    {
        RuleFor(x => x.Rating).NotNull().InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(CommentMaxLength);
    }
}
