using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="RentalOverdueTests"/>.</summary>
public class RentalOverdueNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);
    private static readonly DateTimeOffset Now = new(Today.ToDateTime(new TimeOnly(11, 30)), TimeSpan.Zero);
    private static readonly Guid ServiceId = Guid.NewGuid();

    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly IDbContextTransaction _transaction = Substitute.For<IDbContextTransaction>();
    private readonly IAvailabilityNotifier _availability = Substitute.For<IAvailabilityNotifier>();
    private readonly RentalService _service;

    public RentalOverdueNegativeTests()
    {
        _service = new RentalService(
            _rentals, Substitute.For<IItemRepository>(), Substitute.For<IDiscountTierRepository>(),
            new PricingService(), _availability, new FixedTimeProvider(Now), NullLogger<RentalService>.Instance);

        _rentals.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
    }

    private Rental GivenRental(RentalStatus status, int endOffset)
    {
        var rental = new Rental
        {
            Id = 5,
            ItemId = 1,
            Item = new Item { Id = 1, Name = "Sony A7 IV", Brand = "Sony", Description = "Camera" },
            Customer = new AppUser { FullName = "Mari Maasikas", Email = "mari@example.com" },
            Status = status,
            StartDate = Today.AddDays(endOffset - 2),
            EndDate = Today.AddDays(endOffset),
            DailyPrice = 40m,
            TotalPrice = 120m,
            LateFeePerDay = 60m,
        };
        _rentals.GetForStatusChangeAsync(5, Arg.Any<CancellationToken>()).Returns(rental);
        return rental;
    }

    private async Task ShouldNotSave()
    {
        await _rentals.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Overdue_list_asks_for_rentals_past_today_and_maps_them_for_staff.
    [Fact]
    public async Task Overdue_list_is_empty_when_nothing_is_late()
    {
        _rentals.GetOverdueAsync(Today, Arg.Any<CancellationToken>()).Returns([]);

        Assert.Empty(await _service.GetOverdueAsync());
    }

    // Counterpart of Mark_late_sets_overdue_records_it_and_charges_each_late_day.
    [Fact]
    public async Task Mark_late_on_a_rental_returned_long_ago_is_a_conflict()
    {
        var rental = GivenRental(RentalStatus.Returned, -30);

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));
        Assert.Empty(rental.LateFees);
        Assert.Empty(rental.StatusHistory);
        await ShouldNotSave();
    }

    // Counterpart of Mark_late_on_the_first_late_day_charges_one_day.
    [Fact]
    public async Task Mark_late_a_month_before_the_end_date_charges_nothing()
    {
        var rental = GivenRental(RentalStatus.Issued, 30);

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));
        Assert.Empty(rental.LateFees);
        await ShouldNotSave();
    }

    // Counterpart of Calling_mark_late_again_recalculates_instead_of_charging_twice.
    [Fact]
    public async Task Mark_late_after_the_item_came_back_is_a_conflict_and_keeps_the_fees()
    {
        var rental = GivenRental(RentalStatus.Issued, -2);
        await _service.MarkLateAsync(5, ServiceId);
        rental.Status = RentalStatus.Returned;

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));

        Assert.Equal(2, rental.LateFees.Count);
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Mark_late_on_an_overdue_rental_adds_only_the_new_days.
    [Fact]
    public async Task Mark_late_when_every_late_day_is_charged_adds_no_fee()
    {
        var rental = GivenRental(RentalStatus.Overdue, -3);
        rental.LateFees =
        [
            new LateFee { ChargeDate = Today.AddDays(-2), Amount = 60m },
            new LateFee { ChargeDate = Today.AddDays(-1), Amount = 60m },
            new LateFee { ChargeDate = Today, Amount = 60m },
        ];

        var dto = await _service.MarkLateAsync(5, ServiceId);

        Assert.Equal(3, dto.LateDays);
        Assert.Equal(180m, dto.LateFeeTotal);
        Assert.Empty(rental.StatusHistory);
    }

    // Counterpart of Rental_that_has_not_ended_is_not_late.
    [Fact]
    public async Task Overdue_rental_that_has_not_ended_is_not_charged()
    {
        var rental = GivenRental(RentalStatus.Overdue, 0);

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));
        Assert.Empty(rental.LateFees);
        await ShouldNotSave();
    }

    // Counterpart of Only_issued_or_overdue_rentals_can_be_marked_late.
    [Fact]
    public async Task Rental_with_a_status_outside_the_enum_cannot_be_marked_late()
    {
        var rental = GivenRental((RentalStatus)99, -3);

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));
        Assert.Empty(rental.LateFees);
        await ShouldNotSave();
    }

    // Counterpart of Unknown_rental_is_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Rental_id_that_cannot_exist_is_not_found(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.MarkLateAsync(id, ServiceId));
        await ShouldNotSave();
    }

    // Counterpart of Mark_late_announces_the_late_days_after_it_is_committed.
    [Fact]
    public async Task Refused_mark_late_announces_nothing()
    {
        GivenRental(RentalStatus.Booked, -3);

        await Assert.ThrowsAsync<ConflictException>(() => _service.MarkLateAsync(5, ServiceId));
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Mark_late_announces_a_new_late_day.
    [Fact]
    public async Task Mark_late_with_no_new_late_day_announces_nothing()
    {
        var rental = GivenRental(RentalStatus.Overdue, -1);
        rental.LateFees = [new LateFee { ChargeDate = Today, Amount = 60m }];

        await _service.MarkLateAsync(5, ServiceId);

        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Mark_late_again_on_the_same_day_announces_nothing_new.
    [Fact]
    public async Task Mark_late_of_an_unknown_rental_announces_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.MarkLateAsync(404, ServiceId));
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }
}

/// <summary>Negative counterparts of <see cref="RentalQuoteTests"/>.</summary>
public class RentalQuoteNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 13);

    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly RentalService _service;

    public RentalQuoteNegativeTests()
    {
        _service = new RentalService(
            Substitute.For<IRentalRepository>(), _items, Substitute.For<IDiscountTierRepository>(), new PricingService(),
            Substitute.For<IAvailabilityNotifier>(),
            new FixedTimeProvider(new DateTimeOffset(Today.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero)),
            NullLogger<RentalService>.Instance);

        _items.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Item
        {
            Id = 1, Name = "DJI Mini 4 Pro", Brand = "DJI", Description = "Drone", DailyPrice = 45m, Deposit = 800m,
            Category = new Category { Id = 3, Name = "Drones", Slug = "drones" },
        });
    }

    // Counterpart of Quote_uses_the_item_prices_and_the_tier_for_the_rental_length.
    [Fact]
    public async Task Quote_ending_one_day_before_it_starts_is_rejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetQuoteAsync(1, Today.AddDays(1), Today));
    }

    // Counterpart of Short_rental_gets_no_discount.
    [Fact]
    public async Task Quote_for_yesterday_only_is_rejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetQuoteAsync(1, Today.AddDays(-1), Today.AddDays(-1)));
    }

    // Counterpart of Unknown_item_is_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public async Task Item_id_that_cannot_exist_is_not_found(int itemId)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetQuoteAsync(itemId, Today, Today.AddDays(1)));
    }

    // Counterpart of Range_starting_in_the_past_is_rejected.
    [Fact]
    public async Task Range_starting_on_the_first_possible_day_is_rejected_without_reading_the_item()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetQuoteAsync(1, DateOnly.MinValue, Today));
        await _items.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }

    // Counterpart of Range_ending_before_it_starts_is_rejected.
    [Fact]
    public async Task Reversed_range_far_in_the_future_is_rejected_without_reading_the_item()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetQuoteAsync(1, Today.AddYears(1), Today.AddMonths(6)));
        await _items.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }
}
