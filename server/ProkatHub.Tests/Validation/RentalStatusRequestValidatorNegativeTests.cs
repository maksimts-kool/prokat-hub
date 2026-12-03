using FluentValidation.TestHelper;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>Negative counterparts of <see cref="ChangeRentalStatusRequestValidatorTests"/>.</summary>
public class ChangeRentalStatusRequestValidatorNegativeTests
{
    private readonly ChangeRentalStatusRequestValidator _validator = new();

    // Counterpart of Status_is_required.
    [Fact]
    public void Note_without_a_status_is_rejected()
    {
        _validator.TestValidate(new ChangeRentalStatusRequest { Note = "Serial checked" })
            .ShouldHaveValidationErrorFor(x => x.Status)
            .Only();
    }

    // Counterpart of Status_must_be_a_known_value.
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public void Status_numbers_outside_the_enum_are_rejected(int status)
    {
        _validator.TestValidate(new ChangeRentalStatusRequest { Status = (RentalStatus)status })
            .ShouldHaveValidationErrorFor(x => x.Status);
    }

    // Counterpart of Note_has_a_length_limit.
    [Fact]
    public void Huge_note_and_unknown_status_are_both_reported()
    {
        var result = _validator.TestValidate(
            new ChangeRentalStatusRequest { Status = (RentalStatus)99, Note = new string('x', 10_000) });

        result.ShouldHaveValidationErrorFor(x => x.Status);
        result.ShouldHaveValidationErrorFor(x => x.Note);
    }

    // Counterpart of Status_with_a_note_is_valid.
    [Fact]
    public void Valid_note_does_not_make_an_unknown_status_valid()
    {
        _validator.TestValidate(new ChangeRentalStatusRequest { Status = (RentalStatus)99, Note = "Serial checked" })
            .ShouldHaveValidationErrorFor(x => x.Status)
            .Only();
    }
}

/// <summary>Negative counterparts of <see cref="RentalListQueryValidatorTests"/>.</summary>
public class RentalListQueryValidatorNegativeTests
{
    private readonly RentalListQueryValidator _validator = new();

    // Counterpart of Empty_query_is_valid.
    [Fact]
    public void Unknown_status_in_the_filter_is_rejected()
    {
        _validator.TestValidate(new RentalListQuery { Status = [RentalStatus.Booked, (RentalStatus)42] })
            .ShouldHaveValidationErrorFor("Status[1]");
    }

    // Counterpart of From_must_not_be_after_to.
    [Fact]
    public void Reversed_range_of_extreme_dates_is_rejected()
    {
        _validator.TestValidate(new RentalListQuery { From = DateOnly.MaxValue, To = DateOnly.MinValue })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of Page_and_page_size_are_bounded.
    [Theory]
    [InlineData(-1, 20)]
    [InlineData(int.MinValue, 20)]
    [InlineData(1, -1)]
    [InlineData(1, int.MaxValue)]
    public void Negative_and_extreme_page_values_are_rejected(int page, int pageSize)
    {
        Assert.Single(_validator.TestValidate(new RentalListQuery { Page = page, PageSize = pageSize }).Errors);
    }
}
