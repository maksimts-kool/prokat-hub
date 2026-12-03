using ProkatHub.Api.Domain;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Services;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="PricingServiceTests"/>.</summary>
public class PricingServiceNegativeTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);

    private static readonly DiscountTier[] Tiers =
    [
        new() { Name = "3+ days", MinDays = 3, Percent = 10m },
        new() { Name = "7+ days", MinDays = 7, Percent = 20m },
        new() { Name = "14+ days", MinDays = 14, Percent = 30m },
    ];

    private readonly PricingService _pricing = new();

    // Counterpart of One_day_rental_has_no_discount.
    [Fact]
    public void Negative_daily_price_is_rejected()
    {
        var error = Assert.Throws<BadRequestException>(() => _pricing.Calculate(-45m, 800m, Start, Start, Tiers));

        Assert.Equal(400, error.StatusCode);
    }

    // Counterpart of Applies_the_discount_tier_reached_by_the_rental_length.
    [Theory]
    [InlineData(-5)]
    [InlineData(101)]
    public void Discount_tier_outside_0_to_100_percent_is_rejected(decimal percent)
    {
        DiscountTier[] tiers = [new() { Name = "Broken", MinDays = 1, Percent = percent }];

        Assert.Throws<BadRequestException>(() => _pricing.Calculate(10m, 100m, Start, Start.AddDays(2), tiers));
    }

    // Counterpart of Total_is_subtotal_minus_discount_and_deposit_is_separate.
    [Fact]
    public void Negative_deposit_is_rejected()
    {
        Assert.Throws<BadRequestException>(() => _pricing.Calculate(45m, -800m, Start, Start.AddDays(6), Tiers));
    }

    // Counterpart of Deposit_is_never_discounted.
    [Fact]
    public void End_date_one_day_before_the_start_is_rejected_even_at_zero_price()
    {
        Assert.Throws<BadRequestException>(() => _pricing.Calculate(0m, 0m, Start, Start.AddDays(-1), []));
    }

    // Counterpart of Discount_is_rounded_to_cents.
    [Fact]
    public void Range_from_the_last_to_the_first_possible_day_is_rejected()
    {
        Assert.Throws<BadRequestException>(() => _pricing.Calculate(10m, 0m, DateOnly.MaxValue, DateOnly.MinValue, Tiers));
    }

    // Counterpart of Tier_order_does_not_matter.
    [Fact]
    public void Missing_tier_list_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => _pricing.Calculate(10m, 0m, Start, Start, null!));
    }

    // Counterpart of No_tiers_means_no_discount.
    [Fact]
    public void Null_entry_in_the_tier_list_is_rejected()
    {
        Assert.Throws<BadRequestException>(() => _pricing.Calculate(10m, 0m, Start, Start, [Tiers[0], null!]));
    }

    // Counterpart of Range_across_the_new_year_counts_every_day.
    [Fact]
    public void Tier_the_rental_does_not_reach_gives_no_discount()
    {
        DiscountTier[] tiers = [new() { Name = "3+ days", MinDays = 3, Percent = 50m }];

        var quote = _pricing.Calculate(10m, 0m, new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 1), tiers);

        Assert.Equal(2, quote.Days);
        Assert.Equal(0m, quote.DiscountPercent);
        Assert.Equal(20m, quote.TotalPrice);
    }

    // Counterpart of End_date_before_start_date_is_rejected.
    [Fact]
    public void End_date_a_year_before_the_start_is_rejected()
    {
        var error = Assert.Throws<BadRequestException>(
            () => _pricing.Calculate(20m, 0m, Start, Start.AddYears(-1), Tiers));

        Assert.Equal("Bad request", error.Title);
    }
}
