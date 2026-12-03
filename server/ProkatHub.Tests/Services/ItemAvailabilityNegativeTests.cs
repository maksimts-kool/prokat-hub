using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="ItemAvailabilityTests"/>.</summary>
public class ItemAvailabilityNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 12);

    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly ItemService _service;

    public ItemAvailabilityNegativeTests()
    {
        _service = new ItemService(
            _items, Substitute.For<ICategoryRepository>(), _rentals,
            new FixedTimeProvider(new DateTimeOffset(Today.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero)),
            NullLogger<ItemService>.Instance);

        _items.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Item
        {
            Id = 1, Name = "Sony Alpha 7 IV", Brand = "Sony", Description = "Camera",
            Category = new Category { Id = 1, Name = "Cameras", Slug = "cameras" },
        });
    }

    // Counterpart of Range_without_rentals_is_available.
    [Fact]
    public async Task Range_ending_before_it_starts_is_a_validation_error()
    {
        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetAvailabilityAsync(1, Today.AddDays(5), Today.AddDays(2)));

        Assert.Contains(nameof(DateRangeQuery.From), error.Errors.Keys);
    }

    // Counterpart of Overlapping_booking_makes_the_range_unavailable.
    [Fact]
    public async Task Range_starting_on_the_first_possible_day_is_rejected_before_reading_rentals()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetAvailabilityAsync(1, DateOnly.MinValue, Today));

        await _rentals.DidNotReceiveWithAnyArgs().GetBlockingAsync(default, default, default, default);
    }

    // Counterpart of Overdue_item_stays_taken_until_today.
    [Fact]
    public async Task Yesterday_alone_is_a_validation_error()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetAvailabilityAsync(1, Today.AddDays(-1), Today.AddDays(-1)));
    }

    // Counterpart of Range_starting_in_the_past_is_a_validation_error.
    [Fact]
    public async Task Past_range_of_unknown_item_is_rejected_before_looking_up_the_item()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetAvailabilityAsync(42, Today.AddDays(-3), Today));

        await _items.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }

    // Counterpart of Unknown_item_throws_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Item_id_that_cannot_exist_is_not_found(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAvailabilityAsync(id, Today, Today));
    }

    // Counterpart of Only_booked_issued_and_overdue_rentals_block_the_item.
    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public void Status_values_outside_the_enum_do_not_block_the_item(int status)
    {
        Assert.False(((RentalStatus)status).BlocksItem());
    }
}
