using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="RentalBookingTests"/>.</summary>
public class RentalBookingNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 15);
    private static readonly DateTimeOffset Now = new(Today.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.NewGuid();

    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly IDiscountTierRepository _tiers = Substitute.For<IDiscountTierRepository>();
    private readonly IDbContextTransaction _transaction = Substitute.For<IDbContextTransaction>();
    private readonly IAvailabilityNotifier _availability = Substitute.For<IAvailabilityNotifier>();
    private readonly RentalService _service;

    public RentalBookingNegativeTests()
    {
        _service = new RentalService(
            _rentals, _items, _tiers, new PricingService(), _availability, new FixedTimeProvider(Now),
            NullLogger<RentalService>.Instance);

        _rentals.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _items.GetForBookingAsync(1, Arg.Any<CancellationToken>()).Returns(new Item
        {
            Id = 1, Name = "GoPro HERO13 Black", Brand = "GoPro", Description = "Action camera",
            DailyPrice = 20m, Deposit = 250m, LateFeePerDay = 30m,
        });
        _tiers.GetAllAsync(Arg.Any<CancellationToken>()).Returns([new DiscountTier { Name = "3+ days", MinDays = 3, Percent = 10m }]);
        GivenBlocking();
    }

    private static Rental Rental(RentalStatus status, int startOffset, int endOffset) => new()
    {
        ItemId = 1,
        Status = status,
        StartDate = Today.AddDays(startOffset),
        EndDate = Today.AddDays(endOffset),
    };

    private void GivenBlocking(params Rental[] rentals) =>
        _rentals.GetBlockingAsync(1, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(rentals);

    private async Task ShouldNotBook()
    {
        _rentals.DidNotReceive().Add(Arg.Any<Rental>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Booking_saves_a_rental_priced_on_the_server_and_commits.
    [Fact]
    public async Task Booking_that_ends_before_it_starts_is_rejected_before_the_transaction()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.CreateAsync(CustomerId, 1, Today.AddDays(5), Today.AddDays(2)));

        await _rentals.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await ShouldNotBook();
    }

    // Counterpart of Booking_records_the_first_status_history_entry.
    [Fact]
    public async Task Rejected_booking_records_no_rental_and_no_history()
    {
        GivenBlocking(Rental(RentalStatus.Booked, 0, 0));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today, Today));

        await ShouldNotBook();
        await _rentals.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Item_is_locked_inside_the_transaction_before_availability_is_checked.
    [Fact]
    public async Task Unknown_item_is_not_checked_for_availability()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(CustomerId, 2, Today, Today));

        await _rentals.DidNotReceiveWithAnyArgs().GetBlockingAsync(default, default, default, default);
        await _transaction.Received(1).DisposeAsync();
    }

    // Counterpart of Overlap_with_an_open_rental_is_a_conflict.
    [Theory]
    [InlineData(RentalStatus.Booked)]
    [InlineData(RentalStatus.Issued)]
    [InlineData(RentalStatus.Overdue)]
    public async Task Booking_that_ends_on_the_first_day_of_an_open_rental_is_a_conflict(RentalStatus status)
    {
        GivenBlocking(Rental(status, 3, 6));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today.AddDays(1), Today.AddDays(3)));
        await ShouldNotBook();
    }

    // Counterpart of Booking_right_after_another_rental_ends_is_allowed.
    [Fact]
    public async Task Booking_that_starts_on_the_last_day_of_another_rental_is_a_conflict()
    {
        GivenBlocking(Rental(RentalStatus.Booked, 1, 3));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today.AddDays(3), Today.AddDays(5)));
        await ShouldNotBook();
    }

    // Counterpart of Booking_that_ends_the_day_before_another_rental_starts_is_allowed.
    [Fact]
    public async Task Booking_that_ends_on_the_day_another_rental_starts_is_a_conflict()
    {
        GivenBlocking(Rental(RentalStatus.Booked, 5, 8));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today.AddDays(2), Today.AddDays(5)));
        await ShouldNotBook();
    }

    // Counterpart of Contained_or_containing_range_is_a_conflict.
    [Fact]
    public async Task Second_of_several_rentals_overlapping_is_still_a_conflict()
    {
        GivenBlocking(Rental(RentalStatus.Booked, 1, 2), Rental(RentalStatus.Booked, 8, 9));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today.AddDays(5), Today.AddDays(8)));
        await ShouldNotBook();
    }

    // Counterpart of Cancelled_and_returned_rentals_do_not_block_the_same_days.
    [Fact]
    public async Task Booked_rental_still_blocks_even_next_to_cancelled_ones_on_the_same_days()
    {
        GivenBlocking(Rental(RentalStatus.Cancelled, 3, 6), Rental(RentalStatus.Booked, 3, 6), Rental(RentalStatus.Returned, 3, 6));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today.AddDays(3), Today.AddDays(6)));
        await ShouldNotBook();
    }

    // Counterpart of Overdue_item_blocks_today_but_not_tomorrow.
    [Fact]
    public async Task Issued_item_past_its_end_date_blocks_today()
    {
        GivenBlocking(Rental(RentalStatus.Issued, -6, -2));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(CustomerId, 1, Today, Today));
        await ShouldNotBook();
    }

    // Counterpart of Unknown_or_retired_item_is_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Item_id_that_cannot_exist_is_not_found(int itemId)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(CustomerId, itemId, Today, Today));
        await ShouldNotBook();
    }

    // Counterpart of Range_in_the_past_is_rejected_before_the_transaction_starts.
    [Fact]
    public async Task Range_entirely_in_the_past_is_rejected_before_the_transaction_starts()
    {
        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.CreateAsync(CustomerId, 1, DateOnly.MinValue, Today.AddDays(-1)));

        Assert.Contains("From", error.Errors.Keys);
        await _rentals.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Booking_announces_the_booked_days_after_it_is_committed.
    [Fact]
    public async Task Booking_of_an_unknown_item_announces_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(CustomerId, 99, Today, Today.AddDays(1)));

        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Rejected_booking_announces_nothing.
    [Fact]
    public async Task Booking_in_the_past_announces_nothing()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.CreateAsync(CustomerId, 1, Today.AddDays(-2), Today));

        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }
}
