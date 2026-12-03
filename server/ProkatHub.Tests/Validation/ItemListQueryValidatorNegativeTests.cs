using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>Negative counterparts of <see cref="ItemListQueryValidatorTests"/>.</summary>
public class ItemListQueryValidatorNegativeTests
{
    private readonly ItemListQueryValidator _validator = new();

    // Counterpart of Defaults_are_valid_and_sort_by_name.
    [Fact]
    public void Search_longer_than_100_characters_is_rejected()
    {
        _validator.TestValidate(new ItemListQuery { Search = new string('s', 101) })
            .ShouldHaveValidationErrorFor(x => x.Search)
            .Only();
    }

    // Counterpart of Known_sort_values_are_accepted_in_any_case.
    [Theory]
    [InlineData("price desc")]
    [InlineData("nam")]
    [InlineData("name;DROP TABLE Items")]
    [InlineData("popularity,price")]
    [InlineData("-price")]
    public void Misspelled_or_combined_sort_values_are_rejected(string sort)
    {
        _validator.TestValidate(new ItemListQuery { Sort = sort })
            .ShouldHaveValidationErrorFor(x => x.Sort)
            .Only();
    }

    // Counterpart of Unknown_sort_value_is_rejected.
    [Fact]
    public void Negative_prices_are_rejected()
    {
        var result = _validator.TestValidate(new ItemListQuery { MinPrice = -1m, MaxPrice = -0.01m });

        result.ShouldHaveValidationErrorFor(x => x.MinPrice);
        result.ShouldHaveValidationErrorFor(x => x.MaxPrice);
    }

    // Counterpart of Min_price_above_max_price_is_rejected.
    [Fact]
    public void Prices_above_the_limit_are_rejected()
    {
        var result = _validator.TestValidate(new ItemListQuery
        {
            MinPrice = ItemListQueryValidator.PriceLimit + 1m,
            MaxPrice = ItemListQueryValidator.PriceLimit + 0.01m,
        });

        result.ShouldHaveValidationErrorFor(x => x.MinPrice);
        result.ShouldHaveValidationErrorFor(x => x.MaxPrice);
    }

    // Counterpart of Page_and_page_size_out_of_range_are_rejected.
    [Theory]
    [InlineData(-1, 12)]
    [InlineData(int.MinValue, 12)]
    [InlineData(1, -5)]
    [InlineData(1, int.MaxValue)]
    public void Negative_and_extreme_page_values_are_rejected(int page, int pageSize)
    {
        Assert.False(_validator.TestValidate(new ItemListQuery { Page = page, PageSize = pageSize }).IsValid);
    }

    // Counterpart of Blank_search_is_ignored_and_text_is_trimmed.
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Category_id_zero_or_negative_is_rejected(int categoryId)
    {
        _validator.TestValidate(new ItemListQuery { CategoryId = categoryId })
            .ShouldHaveValidationErrorFor(x => x.CategoryId)
            .Only();
    }

    // Counterpart of Both_dates_are_valid.
    [Fact]
    public void Dates_reversed_by_one_day_are_rejected()
    {
        _validator.TestValidate(new ItemListQuery { From = new(2026, 12, 2), To = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of From_without_to_is_rejected.
    [Fact]
    public void From_without_to_is_rejected_even_with_other_valid_filters()
    {
        _validator.TestValidate(new ItemListQuery { Search = "sony", Sort = "price", Page = 2, From = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of To_without_from_is_rejected.
    [Fact]
    public void To_without_from_is_rejected_even_with_other_valid_filters()
    {
        _validator.TestValidate(new ItemListQuery { CategoryId = 1, MinPrice = 5m, To = new(2026, 12, 1) })
            .ShouldHaveValidationErrorFor(x => x.From)
            .Only();
    }

    // Counterpart of From_after_to_is_rejected.
    [Fact]
    public void Range_of_extreme_dates_is_rejected_without_crashing()
    {
        _validator.TestValidate(new ItemListQuery { From = DateOnly.MinValue, To = DateOnly.MaxValue })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }

    // Counterpart of Range_longer_than_the_limit_is_rejected.
    [Fact]
    public void Range_of_two_years_is_rejected()
    {
        var from = new DateOnly(2026, 12, 1);
        _validator.TestValidate(new ItemListQuery { From = from, To = from.AddYears(2) })
            .ShouldHaveValidationErrorFor(x => x.To)
            .Only();
    }
}
