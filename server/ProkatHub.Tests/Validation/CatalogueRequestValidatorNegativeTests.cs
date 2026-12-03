using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>
/// Negative counterparts of <see cref="CatalogueRequestValidatorTests"/>: each test sends wrong or badly formatted
/// data and passes when the validator rejects it.
/// </summary>
public class CatalogueRequestValidatorNegativeTests
{
    private static ItemRequest ValidItem(IReadOnlyList<string>? imageUrls = null, IReadOnlyList<ItemSpecificationDto>? specs = null) =>
        new(1, "Sony A7 IV", "Sony", "Full-frame camera body.", imageUrls, 25m, 300m, 10m, specs);

    // Counterpart of Camel_case_specification_keys_are_accepted.
    [Theory]
    [InlineData("1cpu")]
    [InlineData("cpu_speed")]
    [InlineData("cpü")]
    [InlineData("aBcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO")] // 41 characters
    public void Key_starting_with_a_digit_with_symbols_or_too_long_is_rejected(string key)
    {
        new ItemRequestValidator().TestValidate(ValidItem(specs: [new(key, "16 GB")]))
            .ShouldHaveValidationErrorFor("Specifications[0].Key");
    }

    // Counterpart of Malformed_specification_key_is_rejected.
    [Fact]
    public void Null_specification_entry_is_rejected()
    {
        new ItemRequestValidator().TestValidate(ValidItem(specs: [new("ram", "16 GB"), null!]))
            .ShouldHaveValidationErrorFor("Specifications[1]");
    }

    // Counterpart of Blank_specification_value_and_repeated_keys_are_rejected.
    [Fact]
    public void Missing_and_too_long_specification_values_are_rejected()
    {
        var result = new ItemRequestValidator().TestValidate(ValidItem(specs: [new("ram", null!), new("cpu", new string('x', 201))]));

        result.ShouldHaveValidationErrorFor("Specifications[0].Value");
        result.ShouldHaveValidationErrorFor("Specifications[1].Value");
    }

    // Counterpart of Prices_with_more_than_two_decimals_are_rejected.
    [Fact]
    public void Zero_negative_and_too_large_prices_are_rejected()
    {
        var result = new ItemRequestValidator().TestValidate(ValidItem() with
        {
            DailyPrice = 0m,
            Deposit = -0.01m,
            LateFeePerDay = 100_000.01m,
        });

        result.ShouldHaveValidationErrorFor(x => x.DailyPrice);
        result.ShouldHaveValidationErrorFor(x => x.Deposit);
        result.ShouldHaveValidationErrorFor(x => x.LateFeePerDay);
    }

    // Counterpart of Blank_or_well_formed_slug_is_accepted.
    [Theory]
    [InlineData("gaming consoles")]
    [InlineData("gaming_consoles")]
    [InlineData("mängud")]
    [InlineData("gaming-")]
    public void Slug_with_spaces_underscores_letters_outside_a_z_or_a_trailing_hyphen_is_rejected(string slug)
    {
        new CategoryRequestValidator().TestValidate(new CategoryRequest("Gaming consoles", slug, null))
            .ShouldHaveValidationErrorFor(x => x.Slug);
    }

    // Counterpart of Malformed_slug_is_rejected.
    [Fact]
    public void Too_short_or_too_long_category_fields_are_rejected()
    {
        var result = new CategoryRequestValidator().TestValidate(
            new CategoryRequest("A", new string('a', 101), new string('d', 501)));

        result.ShouldHaveValidationErrorFor(x => x.Name);
        result.ShouldHaveValidationErrorFor(x => x.Slug);
        result.ShouldHaveValidationErrorFor(x => x.Description);
    }

    // Counterpart of No_images_or_http_image_urls_are_accepted.
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("file:///etc/passwd")]
    [InlineData("http//example.com/a7.jpg")]
    [InlineData("/images/a7.jpg")]
    public void Script_data_file_and_relative_urls_are_rejected(string imageUrl)
    {
        new ItemRequestValidator().TestValidate(ValidItem([imageUrl]))
            .ShouldHaveValidationErrorFor("ImageUrls[0]");
    }

    // Counterpart of Other_image_urls_are_rejected.
    [Fact]
    public void Null_or_too_long_image_url_is_rejected()
    {
        var result = new ItemRequestValidator().TestValidate(
            ValidItem(["https://example.com/a7.jpg", null!, "https://example.com/" + new string('a', 500)]));

        result.ShouldHaveValidationErrorFor("ImageUrls[1]");
        result.ShouldHaveValidationErrorFor("ImageUrls[2]");
    }

    // Counterpart of Too_many_images_are_rejected.
    [Fact]
    public void Too_many_specifications_are_rejected()
    {
        var specs = Enumerable.Range(1, ItemRequestValidator.MaxSpecifications + 1)
            .Select(i => new ItemSpecificationDto($"key{i}", "value"))
            .ToList();

        new ItemRequestValidator().TestValidate(ValidItem(specs: specs))
            .ShouldHaveValidationErrorFor(x => x.Specifications);
    }

    // Counterpart of Missing_item_fields_are_reported_per_field.
    [Fact]
    public void Out_of_range_item_fields_are_reported_per_field()
    {
        var result = new ItemRequestValidator().TestValidate(new ItemRequest(
            -5, new string('n', 151), new string('b', 81), new string('d', 2001), null, 100_000.01m, 1_000_000.01m, -1m));

        result.ShouldHaveValidationErrorFor(x => x.CategoryId);
        result.ShouldHaveValidationErrorFor(x => x.Name);
        result.ShouldHaveValidationErrorFor(x => x.Brand);
        result.ShouldHaveValidationErrorFor(x => x.Description);
        result.ShouldHaveValidationErrorFor(x => x.DailyPrice);
        result.ShouldHaveValidationErrorFor(x => x.Deposit);
        result.ShouldHaveValidationErrorFor(x => x.LateFeePerDay);
    }
}
