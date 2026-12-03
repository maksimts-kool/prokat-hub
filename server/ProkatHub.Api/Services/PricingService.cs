using ProkatHub.Api.Domain;
using ProkatHub.Api.Infrastructure;

namespace ProkatHub.Api.Services;

public sealed class PricingService : IPricingService
{
    public RentalQuote Calculate(
        decimal dailyPrice,
        decimal deposit,
        DateOnly startDate,
        DateOnly endDate,
        IEnumerable<DiscountTier> discountTiers)
    {
        ArgumentNullException.ThrowIfNull(discountTiers);
        if (endDate < startDate)
        {
            throw new BadRequestException("The end date must be on or after the start date.");
        }

        if (dailyPrice < 0)
        {
            throw new BadRequestException("The daily price must not be negative.");
        }

        if (deposit < 0)
        {
            throw new BadRequestException("The deposit must not be negative.");
        }

        var tiers = discountTiers.ToList();
        if (tiers.Any(t => t is null || t.Percent is < 0m or > 100m))
        {
            throw new BadRequestException("Every discount tier must have a percent from 0 to 100.");
        }

        var days = endDate.DayNumber - startDate.DayNumber + 1;
        var subtotal = dailyPrice * days;
        var discountPercent = tiers
            .Where(t => t.MinDays <= days)
            .Select(t => t.Percent)
            .DefaultIfEmpty(0m)
            .Max();
        var discountAmount = Math.Round(subtotal * discountPercent / 100m, 2, MidpointRounding.AwayFromZero);

        return new RentalQuote(days, dailyPrice, subtotal, discountPercent, discountAmount, subtotal - discountAmount, deposit);
    }
}
