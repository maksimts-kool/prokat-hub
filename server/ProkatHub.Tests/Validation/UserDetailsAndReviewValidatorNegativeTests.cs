using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>Negative counterparts of <see cref="UserDetailsAndReviewValidatorTests"/>.</summary>
public class UserDetailsAndReviewValidatorNegativeTests
{
    private readonly UpdateUserDetailsRequestValidator _details = new();
    private readonly SaveReviewRequestValidator _review = new();

    private static UpdateUserDetailsRequest Details(
        string phone = "+372 5123 4567", string postalCode = "10117", DateOnly? dateOfBirth = null) =>
        new("Mari Tamm", phone, dateOfBirth ?? new DateOnly(1995, 4, 12), "Narva mnt 7", "Tallinn", postalCode);

    // Counterpart of Complete_details_are_valid.
    [Fact]
    public void Too_long_details_are_rejected()
    {
        var result = _details.TestValidate(new UpdateUserDetailsRequest(
            new string('n', 121), "+372 " + new string('5', 30), new DateOnly(1995, 4, 12),
            new string('a', 201), new string('c', 101), new string('1', 21)));

        result.ShouldHaveValidationErrorFor(x => x.FullName);
        result.ShouldHaveValidationErrorFor(x => x.PhoneNumber);
        result.ShouldHaveValidationErrorFor(x => x.AddressLine);
        result.ShouldHaveValidationErrorFor(x => x.City);
        result.ShouldHaveValidationErrorFor(x => x.PostalCode);
        result.ShouldNotHaveValidationErrorFor(x => x.DateOfBirth);
    }

    // Counterpart of Every_detail_is_required.
    [Fact]
    public void Whitespace_only_and_null_details_are_rejected()
    {
        var result = _details.TestValidate(new UpdateUserDetailsRequest("   ", null!, null, "\t", " ", null!));

        result.ShouldHaveValidationErrorFor(x => x.FullName);
        result.ShouldHaveValidationErrorFor(x => x.PhoneNumber);
        result.ShouldHaveValidationErrorFor(x => x.DateOfBirth);
        result.ShouldHaveValidationErrorFor(x => x.AddressLine);
        result.ShouldHaveValidationErrorFor(x => x.City);
        result.ShouldHaveValidationErrorFor(x => x.PostalCode);
    }

    // Counterpart of Phone_must_look_like_a_number.
    [Theory]
    [InlineData("+")]
    [InlineData("++372 5123 4567")]
    [InlineData("-5123 4567")]
    [InlineData("5123<script>")]
    [InlineData("５１２３４５６７")] // full-width digits
    public void Phone_with_wrong_symbols_is_rejected(string phone) =>
        _details.TestValidate(Details(phone: phone)).ShouldHaveValidationErrorFor(x => x.PhoneNumber).Only();

    // Counterpart of Postal_code_must_be_letters_and_digits.
    [Theory]
    [InlineData(" 10117")]
    [InlineData("-10117")]
    [InlineData("10117;")]
    [InlineData("ÄÖ123")]
    public void Postal_code_with_leading_space_or_symbols_is_rejected(string postalCode) =>
        _details.TestValidate(Details(postalCode: postalCode)).ShouldHaveValidationErrorFor(x => x.PostalCode).Only();

    // Counterpart of Date_of_birth_before_1900_is_invalid.
    [Fact]
    public void Earliest_possible_date_of_birth_is_invalid() =>
        _details.TestValidate(Details(dateOfBirth: DateOnly.MinValue))
            .ShouldHaveValidationErrorFor(x => x.DateOfBirth).Only();

    // Counterpart of Rating_must_be_one_to_five.
    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Negative_and_extreme_ratings_are_rejected(int rating) =>
        _review.TestValidate(new SaveReviewRequest(rating, "ok")).ShouldHaveValidationErrorFor(x => x.Rating).Only();

    // Counterpart of Comment_is_optional_but_limited.
    [Fact]
    public void Huge_comment_and_missing_rating_are_both_reported()
    {
        var result = _review.TestValidate(new SaveReviewRequest(null, new string('a', 100_000)));

        result.ShouldHaveValidationErrorFor(x => x.Rating);
        result.ShouldHaveValidationErrorFor(x => x.Comment);
    }
}
