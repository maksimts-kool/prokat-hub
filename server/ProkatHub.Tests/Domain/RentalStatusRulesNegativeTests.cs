using ProkatHub.Api.Domain;

namespace ProkatHub.Tests.Domain;

/// <summary>Negative counterparts of <see cref="RentalStatusRulesTests"/>.</summary>
public class RentalStatusRulesNegativeTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);

    private static Rental Rental(RentalStatus status, int startOffset, int endOffset) => new()
    {
        Status = status,
        StartDate = Today.AddDays(startOffset),
        EndDate = Today.AddDays(endOffset),
    };

    // Counterpart of Allowed_change_lists_who_may_make_it.
    [Theory]
    [InlineData(99, (int)RentalStatus.Issued)]
    [InlineData((int)RentalStatus.Booked, 99)]
    [InlineData(-1, -1)]
    public void Change_from_or_to_a_status_outside_the_enum_is_allowed_for_nobody(int from, int to)
    {
        Assert.Equal(RentalActor.None, RentalStatusRules.AllowedActors((RentalStatus)from, (RentalStatus)to));
        Assert.False(RentalStatusRules.CanChange((RentalStatus)from, (RentalStatus)to, RentalActor.Staff));
    }

    // Counterpart of Any_other_change_is_allowed_for_nobody.
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    public void Actor_flag_outside_the_enum_is_not_allowed(int actor)
    {
        Assert.False(RentalStatusRules.CanChange(RentalStatus.Booked, RentalStatus.Cancelled, (RentalActor)actor));
    }

    // Counterpart of Nobody_is_not_an_actor.
    [Theory]
    [InlineData(RentalStatus.Booked, RentalStatus.Issued)]
    [InlineData(RentalStatus.Issued, RentalStatus.Returned)]
    [InlineData(RentalStatus.Overdue, RentalStatus.Returned)]
    public void Customer_is_not_allowed_a_staff_only_change(RentalStatus from, RentalStatus to)
    {
        Assert.False(RentalStatusRules.CanChange(from, to, RentalActor.Customer));
    }

    // Counterpart of Booked_rental_takes_exactly_its_own_days.
    [Fact]
    public void Rental_with_a_status_outside_the_enum_takes_no_days()
    {
        var rental = Rental((RentalStatus)99, 10, 14);

        Assert.False(rental.TakesAnyDay(Today.AddDays(5), Today.AddDays(20), Today));
    }

    // Counterpart of Cancelled_and_returned_rentals_take_no_days.
    [Fact]
    public void Booked_rental_that_was_never_picked_up_does_not_take_days_after_its_end()
    {
        var rental = Rental(RentalStatus.Booked, -30, -20);

        Assert.False(rental.TakesAnyDay(Today, Today.AddDays(5), Today));
    }

    // Counterpart of Item_still_out_after_its_end_date_takes_today_but_not_tomorrow.
    [Fact]
    public void Returned_rental_past_its_end_date_does_not_take_today()
    {
        var rental = Rental(RentalStatus.Returned, -7, -3);

        Assert.False(rental.TakesAnyDay(Today, Today, Today));
        Assert.Equal(rental.EndDate, rental.BlockedUntil(Today));
    }

    // Counterpart of Late_days_are_charged_from_the_day_after_the_end_date_up_to_today.
    [Fact]
    public void Nothing_is_charged_before_the_end_date()
    {
        var rental = Rental(RentalStatus.Issued, -2, 5);
        rental.LateFeePerDay = 15m;

        Assert.Empty(rental.ChargeLateDays(Today, DateTimeOffset.UnixEpoch));
        Assert.Empty(rental.LateFees);
    }

    // Counterpart of Charging_again_adds_only_the_days_not_charged_yet.
    [Fact]
    public void Charging_twice_on_the_same_day_adds_nothing_the_second_time()
    {
        var rental = Rental(RentalStatus.Overdue, -6, -3);
        rental.LateFeePerDay = 15m;

        rental.ChargeLateDays(Today, DateTimeOffset.UnixEpoch);
        var added = rental.ChargeLateDays(Today, DateTimeOffset.UnixEpoch);

        Assert.Empty(added);
        Assert.Equal(3, rental.LateFees.Count);
    }

    // Counterpart of Rental_returned_on_time_has_no_late_days.
    [Fact]
    public void Today_long_before_the_rental_starts_charges_nothing()
    {
        var rental = Rental(RentalStatus.Issued, 10, 12);
        rental.LateFeePerDay = 15m;

        Assert.Empty(rental.ChargeLateDays(Today, DateTimeOffset.UnixEpoch));
    }
}
