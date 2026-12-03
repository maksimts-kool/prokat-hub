using ProkatHub.Api.Data;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Mapping;

namespace ProkatHub.Tests.Mapping;

/// <summary>Negative counterparts of <see cref="DemoCatalogueTests"/>.</summary>
public class DemoCatalogueNegativeTests
{
    // Counterpart of Every_demo_item_has_specifications_with_valid_unique_keys.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sony alpha 7 iv")]
    [InlineData(" Sony Alpha 7 IV ")]
    public void Unknown_null_or_differently_written_name_is_not_a_demo_item(string? name)
    {
        Assert.False(DemoCatalogue.IsDemoItem(name));
    }

    // Counterpart of Every_demo_item_has_several_distinct_valid_photos.
    [Fact]
    public void Name_with_url_symbols_cannot_break_out_of_the_photo_url()
    {
        var urls = DemoCatalogue.ImagesFor("a&size=1#x?y=<script>");

        Assert.All(urls, url =>
        {
            Assert.True(Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https");
            Assert.DoesNotContain("&size=", url);
            Assert.DoesNotContain("<script>", url);
            Assert.Equal("placehold.co", uri!.Host);
        });
    }

    // Counterpart of Item_outside_the_demo_catalogue_gets_no_specifications.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SONY ALPHA 7 IV")]
    public void Null_empty_or_differently_written_name_gets_no_specifications(string? name)
    {
        Assert.Empty(DemoCatalogue.SpecificationsFor(name));
    }
}

/// <summary>
/// Negative counterparts of <see cref="MapperTests"/>: entities with missing data map to safe empty values,
/// never to made-up ones.
/// </summary>
public class MapperNegativeTests
{
    private static Item BareItem() => new()
    {
        Id = 9,
        Name = "Bare",
        Brand = "None",
        Description = "No photos, no specifications.",
        Category = new Category { Id = 1, Name = "Misc", Slug = "misc" },
    };

    // Counterpart of Item_category_name_is_flattened.
    [Fact]
    public void Item_without_photos_maps_to_an_empty_photo_list()
    {
        var dto = BareItem().ToDetailsDto();

        Assert.NotNull(dto.ImageUrls);
        Assert.Empty(dto.ImageUrls);
    }

    // Counterpart of Item_specifications_keep_their_order.
    [Fact]
    public void Item_without_specifications_maps_to_an_empty_list()
    {
        Assert.Empty(BareItem().ToDetailsDto().Specifications);
    }

    // Counterpart of Rental_takes_item_fields_and_sums_late_fees.
    [Fact]
    public void Rental_without_photos_or_late_fees_has_no_cover_and_no_late_days()
    {
        var dto = new Rental { Id = 1, Item = BareItem(), StartDate = new(2026, 12, 1), EndDate = new(2026, 12, 1) }.ToDto();

        Assert.Null(dto.ItemImageUrl);
        Assert.Equal(0, dto.LateDays);
        Assert.Equal(0m, dto.LateFeeTotal);
    }

    // Counterpart of User_without_email_maps_to_empty_email.
    [Fact]
    public void User_without_details_is_not_marked_as_having_them()
    {
        var dto = new AppUser { Id = Guid.NewGuid(), Email = "a@b.test", FullName = "No Details", PhoneNumber = "  " }.ToDto([]);

        Assert.False(dto.HasDetails);
        Assert.Empty(dto.Roles);
    }
}
