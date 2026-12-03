using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>Negative counterparts of <see cref="CreateRentalRequestValidatorTests"/>.</summary>
public class CreateRentalRequestValidatorNegativeTests
{
    private readonly CreateRentalRequestValidator _validator = new();

    // Counterpart of Item_and_both_dates_are_required.
    [Fact]
    public void Item_without_dates_is_rejected()
    {
        var result = _validator.TestValidate(new CreateRentalRequest { ItemId = 1 });

        result.ShouldHaveValidationErrorFor(x => x.From);
        result.ShouldHaveValidationErrorFor(x => x.To);
        result.ShouldNotHaveValidationErrorFor(x => x.ItemId);
    }

    // Counterpart of Item_id_must_be_positive.
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void Item_id_zero_or_far_below_zero_is_rejected(int itemId)
    {
        _validator.TestValidate(new CreateRentalRequest { ItemId = itemId, From = new(2026, 12, 1), To = new(2026, 12, 2) })
            .ShouldHaveValidationErrorFor(x => x.ItemId)
            .Only();
    }

    // Counterpart of From_must_not_be_after_to.
    [Fact]
    public void Range_from_the_first_to_the_last_possible_day_is_rejected_without_crashing()
    {
        _validator.TestValidate(new CreateRentalRequest { ItemId = 1, From = DateOnly.MinValue, To = DateOnly.MaxValue })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of Range_longer_than_the_limit_is_rejected.
    [Fact]
    public void Missing_end_date_is_rejected()
    {
        _validator.TestValidate(new CreateRentalRequest { ItemId = 1, From = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of Valid_request_has_no_errors.
    [Fact]
    public void Valid_dates_without_an_item_are_rejected()
    {
        _validator.TestValidate(new CreateRentalRequest { From = new(2026, 12, 1), To = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.ItemId)
            .Only();
    }
}

/// <summary>Negative counterparts of <see cref="DateRangeQueryValidatorTests"/>.</summary>
public class DateRangeQueryValidatorNegativeTests
{
    private readonly DateRangeQueryValidator _validator = new();

    // Counterpart of One_day_range_is_valid.
    [Fact]
    public void Start_date_alone_is_rejected()
    {
        _validator.TestValidate(new DateRangeQuery { From = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of Both_dates_are_required.
    [Fact]
    public void End_date_alone_is_rejected()
    {
        _validator.TestValidate(new DateRangeQuery { To = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of From_after_to_is_rejected.
    [Fact]
    public void Reversed_range_of_extreme_dates_is_rejected_without_crashing()
    {
        _validator.TestValidate(new DateRangeQuery { From = DateOnly.MaxValue, To = DateOnly.MinValue })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of Range_longer_than_the_limit_is_rejected.
    [Fact]
    public void Range_of_many_years_is_rejected()
    {
        _validator.TestValidate(new DateRangeQuery { From = new(2026, 1, 1), To = new(2036, 1, 1) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }
}

/// <summary>Negative counterparts of <see cref="RentalQuoteQueryValidatorTests"/>.</summary>
public class RentalQuoteQueryValidatorNegativeTests
{
    private readonly RentalQuoteQueryValidator _validator = new();

    // Counterpart of Item_and_both_dates_are_required.
    [Fact]
    public void Dates_without_an_item_are_rejected()
    {
        _validator.TestValidate(new RentalQuoteQuery { From = new(2026, 12, 1), To = new(2026, 12, 2) })
            .ShouldHaveValidationErrorFor(x => x.ItemId)
            .Only();
    }

    // Counterpart of Item_id_must_be_positive.
    [Fact]
    public void Item_id_far_below_zero_is_rejected()
    {
        _validator.TestValidate(new RentalQuoteQuery { ItemId = int.MinValue, From = new(2026, 12, 1), To = new(2026, 12, 2) })
            .ShouldHaveValidationErrorFor(x => x.ItemId)
            .Only();
    }

    // Counterpart of Date_range_rules_still_apply.
    [Fact]
    public void Too_long_range_is_rejected()
    {
        var from = new DateOnly(2026, 12, 1);
        _validator.TestValidate(new RentalQuoteQuery { ItemId = 1, From = from, To = from.AddDays(DateRangeQuery.MaxDays) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of Valid_query_has_no_errors.
    [Fact]
    public void Valid_dates_with_a_negative_item_id_are_rejected()
    {
        _validator.TestValidate(new RentalQuoteQuery { ItemId = -1, From = new(2026, 12, 1), To = new(2026, 12, 7) })
            .ShouldHaveValidationErrorFor(x => x.ItemId)
            .Only();
    }
}

/// <summary>Negative counterparts of <see cref="PopularItemsQueryValidatorTests"/>.</summary>
public class PopularItemsQueryValidatorNegativeTests
{
    private readonly PopularItemsQueryValidator _validator = new();

    // Counterpart of No_dates_means_all_time.
    [Fact]
    public void Negative_top_is_rejected()
    {
        _validator.TestValidate(new PopularItemsQuery { Top = -1 }).ShouldHaveValidationErrorFor(x => x.Top).Only();
    }

    // Counterpart of Past_ranges_of_any_length_are_accepted.
    [Fact]
    public void Range_reversed_by_one_day_is_rejected()
    {
        _validator.TestValidate(new PopularItemsQuery { From = new(2026, 11, 2), To = new(2026, 11, 1) })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of One_date_without_the_other_is_rejected.
    [Fact]
    public void One_date_and_a_bad_top_are_both_reported()
    {
        var result = _validator.TestValidate(new PopularItemsQuery { From = new(2026, 11, 1), Top = 0 });

        result.ShouldHaveValidationErrorFor(x => x.To);
        result.ShouldHaveValidationErrorFor(x => x.Top);
    }

    // Counterpart of Reversed_range_is_rejected.
    [Fact]
    public void Reversed_range_of_extreme_dates_is_rejected()
    {
        _validator.TestValidate(new PopularItemsQuery { From = DateOnly.MaxValue, To = DateOnly.MinValue })
            .ShouldHaveValidationErrorFor(x => x.From);
    }

    // Counterpart of Top_outside_1_to_50_is_rejected.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Extreme_top_values_are_rejected(int top)
    {
        _validator.TestValidate(new PopularItemsQuery { Top = top }).ShouldHaveValidationErrorFor(x => x.Top);
    }
}
