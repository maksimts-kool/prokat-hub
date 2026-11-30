using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

public class UserDetailsAndReviewValidatorTests
{
    private readonly UpdateUserDetailsRequestValidator _details = new();
    private readonly SaveReviewRequestValidator _review = new();

    private static UpdateUserDetailsRequest Details(
        string phone = "+372 5123 4567", string postalCode = "10117", DateOnly? dateOfBirth = null) =>
        new("Mari Tamm", phone, dateOfBirth ?? new DateOnly(1995, 4, 12), "Narva mnt 7", "Tallinn", postalCode);

    [Fact]
    public void Complete_details_are_valid() =>
        _details.TestValidate(Details()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Every_detail_is_required()
    {
        var result = _details.TestValidate(new UpdateUserDetailsRequest("", "", null, "", "", ""));

        result.ShouldHaveValidationErrorFor(x => x.FullName);
        result.ShouldHaveValidationErrorFor(x => x.PhoneNumber);
        result.ShouldHaveValidationErrorFor(x => x.DateOfBirth);
        result.ShouldHaveValidationErrorFor(x => x.AddressLine);
        result.ShouldHaveValidationErrorFor(x => x.City);
        result.ShouldHaveValidationErrorFor(x => x.PostalCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12")]
    [InlineData("+372 5123 4567 ext. 2")]
    public void Phone_must_look_like_a_number(string phone) =>
        _details.TestValidate(Details(phone: phone)).ShouldHaveValidationErrorFor(x => x.PhoneNumber).Only();

    [Fact]
    public void Postal_code_must_be_letters_and_digits() =>
        _details.TestValidate(Details(postalCode: "#10117")).ShouldHaveValidationErrorFor(x => x.PostalCode).Only();

    [Fact]
    public void Date_of_birth_before_1900_is_invalid() =>
        _details.TestValidate(Details(dateOfBirth: new DateOnly(1899, 12, 31)))
            .ShouldHaveValidationErrorFor(x => x.DateOfBirth).Only();

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_must_be_one_to_five(int? rating) =>
        _review.TestValidate(new SaveReviewRequest(rating, "ok")).ShouldHaveValidationErrorFor(x => x.Rating).Only();

    [Fact]
    public void Comment_is_optional_but_limited()
    {
        _review.TestValidate(new SaveReviewRequest(5, null)).ShouldNotHaveAnyValidationErrors();
        _review.TestValidate(new SaveReviewRequest(5, new string('a', SaveReviewRequestValidator.CommentMaxLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Comment).Only();
    }
}
