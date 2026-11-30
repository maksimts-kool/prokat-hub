using FluentValidation;
using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Validation;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().Length(8, 100);
        RuleFor(x => x.FullName).NotEmpty().Length(2, 120);
    }
}

public sealed class UpdateUserDetailsRequestValidator : AbstractValidator<UpdateUserDetailsRequest>
{
    public UpdateUserDetailsRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Length(2, 120);
        // Digits with an optional leading +, and spaces, dashes or brackets between them.
        RuleFor(x => x.PhoneNumber).NotEmpty().MaximumLength(30)
            .Matches(@"^\+?[0-9][0-9 ()\-]{5,}$").WithMessage("Enter a valid phone number.");
        // The 18+ age check needs today's date, so the service does it.
        RuleFor(x => x.DateOfBirth).NotNull()
            .GreaterThanOrEqualTo(new DateOnly(1900, 1, 1)).WithMessage("Enter a valid date of birth.");
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().MaximumLength(20)
            .Matches(@"^[A-Za-z0-9][A-Za-z0-9 \-]*$").WithMessage("Enter a valid postal code.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}
