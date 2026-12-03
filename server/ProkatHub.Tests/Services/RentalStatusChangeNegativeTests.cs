using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="RentalStatusChangeTests"/>.</summary>
public class RentalStatusChangeNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);
    private static readonly DateTimeOffset Now = new(Today.ToDateTime(new TimeOnly(11, 30)), TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid StaffId = Guid.NewGuid();

    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly IDbContextTransaction _transaction = Substitute.For<IDbContextTransaction>();
    private readonly IAvailabilityNotifier _availability = Substitute.For<IAvailabilityNotifier>();
    private readonly RentalService _service;

    public RentalStatusChangeNegativeTests()
    {
        _service = new RentalService(
            _rentals, Substitute.For<IItemRepository>(), Substitute.For<IDiscountTierRepository>(),
            new PricingService(), _availability, new FixedTimeProvider(Now), NullLogger<RentalService>.Instance);

        _rentals.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
    }

    private Rental GivenRental(RentalStatus status, int startOffset, int endOffset)
    {
        var rental = new Rental
        {
            Id = 5,
            ItemId = 1,
            Item = new Item { Id = 1, Name = "Sony A7 IV", Brand = "Sony", Description = "Camera" },
            CustomerId = CustomerId,
            Status = status,
            StartDate = Today.AddDays(startOffset),
            EndDate = Today.AddDays(endOffset),
            DailyPrice = 40m,
            TotalPrice = 120m,
            LateFeePerDay = 50m,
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

    // Counterpart of Staff_issues_a_booked_rental_and_the_change_is_recorded.
    [Fact]
    public async Task Staff_cannot_issue_a_cancelled_rental()
    {
        var rental = GivenRental(RentalStatus.Cancelled, 0, 2);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Issued, "Serial checked", StaffId, RentalActor.Staff));

        Assert.Null(rental.IssuedAt);
        Assert.Empty(rental.StatusHistory);
        await ShouldNotSave();
    }

    // Counterpart of Customer_cancels_their_own_booking.
    [Fact]
    public async Task Customer_cannot_cancel_a_rental_that_is_already_issued()
    {
        var rental = GivenRental(RentalStatus.Issued, -1, 2);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Cancelled, null, CustomerId, RentalActor.Customer));

        Assert.Equal(RentalStatus.Issued, rental.Status);
        await ShouldNotSave();
    }

    // Counterpart of Customer_cannot_see_another_customers_rental.
    [Fact]
    public async Task Customer_with_an_empty_user_id_cannot_see_the_rental()
    {
        GivenRental(RentalStatus.Booked, 3, 5);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Cancelled, null, Guid.Empty, RentalActor.Customer));
        await ShouldNotSave();
    }

    // Counterpart of Unknown_rental_is_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Rental_id_that_cannot_exist_is_not_found(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ChangeStatusAsync(id, RentalStatus.Cancelled, null, StaffId, RentalActor.Staff));
        await ShouldNotSave();
    }

    // Counterpart of Customer_cannot_make_a_staff_only_change.
    [Fact]
    public async Task Actor_none_cannot_make_any_change()
    {
        var rental = GivenRental(RentalStatus.Booked, 3, 5);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Cancelled, null, StaffId, RentalActor.None));

        Assert.Equal(RentalStatus.Booked, rental.Status);
        await ShouldNotSave();
    }

    // Counterpart of Invalid_change_is_a_conflict_even_for_staff.
    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public async Task Change_to_a_status_outside_the_enum_is_a_conflict(int status)
    {
        var rental = GivenRental(RentalStatus.Booked, 0, 2);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, (RentalStatus)status, null, StaffId, RentalActor.Staff));

        Assert.Equal(RentalStatus.Booked, rental.Status);
        await ShouldNotSave();
    }

    // Counterpart of Rental_can_only_be_issued_between_its_start_and_end_date.
    [Fact]
    public async Task Rental_that_ended_weeks_ago_cannot_be_issued()
    {
        var rental = GivenRental(RentalStatus.Booked, -30, -20);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Issued, null, StaffId, RentalActor.Staff));

        Assert.Null(rental.IssuedAt);
        await ShouldNotSave();
    }

    // Counterpart of Returning_an_overdue_rental_charges_the_late_days_not_charged_yet.
    [Fact]
    public async Task Returning_a_rental_twice_is_a_conflict_and_charges_nothing_more()
    {
        var rental = GivenRental(RentalStatus.Returned, -6, -3);
        rental.LateFees.Add(new LateFee { ChargeDate = Today.AddDays(-2), Amount = 50m });

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Returned, null, StaffId, RentalActor.Staff));

        Assert.Single(rental.LateFees);
        await ShouldNotSave();
    }

    // Counterpart of Returning_on_time_charges_nothing.
    [Fact]
    public async Task Rental_that_was_never_issued_cannot_be_returned()
    {
        var rental = GivenRental(RentalStatus.Booked, -2, 0);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Returned, null, StaffId, RentalActor.Staff));

        Assert.Null(rental.ReturnedAt);
        await ShouldNotSave();
    }

    // Counterpart of Staff_list_is_paged_with_customer_details.
    [Fact]
    public async Task Staff_list_page_past_the_end_is_empty()
    {
        var query = new RentalListQuery { Page = 50, PageSize = 10 };
        _rentals.GetPageAsync(query, Arg.Any<CancellationToken>()).Returns(([], 3));

        var page = await _service.GetPageAsync(query);

        Assert.Empty(page.Items);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
    }

    // Counterpart of Cancelling_announces_the_booked_days_after_it_is_committed.
    [Fact]
    public async Task Refused_cancel_by_another_customer_announces_nothing()
    {
        GivenRental(RentalStatus.Booked, 3, 5);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Cancelled, null, Guid.NewGuid(), RentalActor.Customer));
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Returning_early_announces_the_days_up_to_the_planned_end.
    [Fact]
    public async Task Return_attempted_by_a_customer_announces_nothing()
    {
        GivenRental(RentalStatus.Issued, -2, 3);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Returned, null, CustomerId, RentalActor.Customer));
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Returning_an_overdue_rental_announces_the_days_up_to_today.
    [Fact]
    public async Task Returning_a_cancelled_rental_announces_nothing()
    {
        GivenRental(RentalStatus.Cancelled, -6, -3);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Returned, null, StaffId, RentalActor.Staff));
        await _availability.DidNotReceiveWithAnyArgs().AvailabilityChangedAsync(default, default, default);
    }

    // Counterpart of Issuing_announces_nothing_because_the_item_stays_taken.
    [Fact]
    public async Task Issuing_before_the_start_date_is_refused_and_saves_nothing()
    {
        GivenRental(RentalStatus.Booked, 1, 3);

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.ChangeStatusAsync(5, RentalStatus.Issued, null, StaffId, RentalActor.Staff));
        await ShouldNotSave();
    }
}
