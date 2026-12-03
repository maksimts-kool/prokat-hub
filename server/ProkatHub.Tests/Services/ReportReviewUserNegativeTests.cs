using FluentValidation.TestHelper;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Api.Validation;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="ReportServiceTests"/>.</summary>
public class ReportServiceNegativeTests
{
    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly To = new(2026, 11, 30);

    private readonly IReportRepository _repository = Substitute.For<IReportRepository>();
    private readonly ReportService _service;

    public ReportServiceNegativeTests() => _service = new ReportService(_repository);

    private static ItemRentalStats Stats(int id, string name, int count, decimal total, bool active = true) =>
        new(id, name, "Sony", "Cameras", active, count, count * 2, total, 0m);

    // Counterpart of Items_are_ranked_by_rentals_then_revenue_then_name.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(PopularItemsQuery.MaxTop + 1)]
    public async Task Top_outside_the_allowed_range_is_rejected_before_reading(int top)
    {
        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetPopularItemsAsync(new PopularItemsQuery { From = From, To = To, Top = top }));

        Assert.Contains(nameof(PopularItemsQuery.Top), error.Errors.Keys);
        await _repository.DidNotReceiveWithAnyArgs().GetItemRentalStatsAsync(default, default, default);
    }

    // Counterpart of Revenue_adds_late_fees_and_totals_cover_items_beyond_the_top.
    [Fact]
    public async Task Reversed_range_is_rejected_before_reading()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetPopularItemsAsync(new PopularItemsQuery { From = To, To = From }));
        await _repository.DidNotReceiveWithAnyArgs().GetItemRentalStatsAsync(default, default, default);
    }

    // Counterpart of Retired_items_are_flagged.
    [Fact]
    public async Task Active_items_are_not_flagged_as_retired()
    {
        _repository.GetItemRentalStatsAsync(From, To, Arg.Any<CancellationToken>()).Returns([Stats(1, "Camera", 1, 50m)]);

        var report = await _service.GetPopularItemsAsync(new PopularItemsQuery { From = From, To = To });

        Assert.False(Assert.Single(report.Items).IsRetired);
    }

    // Counterpart of No_rentals_gives_an_empty_report.
    [Fact]
    public async Task One_date_without_the_other_is_rejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.GetPopularItemsAsync(new PopularItemsQuery { From = From }));
        await _repository.DidNotReceiveWithAnyArgs().GetItemRentalStatsAsync(default, default, default);
    }
}

/// <summary>Negative counterparts of <see cref="ReviewServiceTests"/>.</summary>
public class ReviewServiceNegativeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid OtherId = Guid.NewGuid();

    private readonly IReviewRepository _reviews = Substitute.For<IReviewRepository>();
    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly ReviewService _service;

    public ReviewServiceNegativeTests()
    {
        _service = new ReviewService(_reviews, _items, new FixedTimeProvider(Now), NullLogger<ReviewService>.Instance);
        _items.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Item
        {
            Id = 1, Name = "GoPro HERO13 Black", Brand = "GoPro", Description = "Action camera",
        });
    }

    private static Review Review(int id, int rating, Guid customerId) => new()
    {
        Id = id,
        ItemId = 1,
        CustomerId = customerId,
        Customer = new AppUser { Id = customerId, FullName = "Mari Tamm" },
        Rating = rating,
        Comment = "Good",
        CreatedAt = Now.AddDays(-id),
    };

    // Counterpart of Short_name_keeps_the_first_name_and_last_initial.
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Missing_or_blank_name_is_shown_as_customer(string? fullName) =>
        Assert.Equal("Customer", ReviewService.ShortName(fullName));

    // Counterpart of Summary_counts_stars_and_rounds_the_average.
    [Fact]
    public async Task Stored_rating_outside_1_to_5_is_not_counted_and_does_not_crash()
    {
        _reviews.GetForItemAsync(1, Arg.Any<CancellationToken>()).Returns(
            [Review(1, 0, CustomerId), Review(2, 9, OtherId), Review(3, 4, Guid.NewGuid())]);

        var dto = await _service.GetForItemAsync(1, null, viewerIsCustomer: false);

        Assert.Equal([0, 0, 0, 1, 0], dto.RatingCounts);
    }

    // Counterpart of Anonymous_viewer_cannot_review_and_empty_item_has_no_average.
    [Fact]
    public async Task Signed_in_staff_member_cannot_review()
    {
        _reviews.GetForItemAsync(1, Arg.Any<CancellationToken>()).Returns([]);

        var dto = await _service.GetForItemAsync(1, OtherId, viewerIsCustomer: false);

        Assert.False(dto.CanReview);
        await _reviews.DidNotReceive().HasReturnedRentalAsync(Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // Counterpart of Unknown_item_is_not_found.
    [Fact]
    public async Task Saving_a_review_of_an_unknown_item_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.SaveAsync(99, CustomerId, new SaveReviewRequest(5, "Great")));
        _reviews.DidNotReceive().Add(Arg.Any<Review>());
    }

    // Counterpart of Saving_without_a_returned_rental_is_forbidden.
    [Fact]
    public async Task Deleting_an_unknown_review_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(404, CustomerId, isStaff: true));
        _reviews.DidNotReceive().Remove(Arg.Any<Review>());
    }

    // Counterpart of Saving_the_first_time_adds_a_trimmed_review.
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-3)]
    public async Task Saving_without_a_rating_from_1_to_5_is_a_validation_error(int? rating)
    {
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(true);

        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.SaveAsync(1, CustomerId, new SaveReviewRequest(rating, "Nice")));

        Assert.Contains(nameof(SaveReviewRequest.Rating), error.Errors.Keys);
        _reviews.DidNotReceive().Add(Arg.Any<Review>());
        await _reviews.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Saving_again_replaces_the_existing_review.
    [Fact]
    public async Task Saving_again_with_a_too_long_comment_leaves_the_existing_review_unchanged()
    {
        var existing = Review(7, 2, CustomerId);
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(true);
        _reviews.GetByItemAndCustomerAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(existing);

        await Assert.ThrowsAsync<RequestValidationException>(() => _service.SaveAsync(
            1, CustomerId, new SaveReviewRequest(5, new string('a', SaveReviewRequestValidator.CommentMaxLength + 1))));

        Assert.Equal(2, existing.Rating);
        Assert.Equal("Good", existing.Comment);
        Assert.Null(existing.UpdatedAt);
    }

    // Counterpart of Only_the_author_or_staff_can_delete.
    [Fact]
    public async Task Customer_with_an_empty_user_id_cannot_delete_a_review()
    {
        _reviews.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(Review(3, 4, CustomerId));

        await Assert.ThrowsAsync<ForbiddenException>(() => _service.DeleteAsync(3, Guid.Empty, isStaff: false));
        _reviews.DidNotReceive().Remove(Arg.Any<Review>());
    }
}

/// <summary>Negative counterparts of <see cref="UserServiceTests"/>.</summary>
public class UserServiceNegativeTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly UserService _service;

    public UserServiceNegativeTests() => _service = new UserService(_users, _rentals);

    // Counterpart of Page_maps_users_with_roles_and_rental_counts.
    [Fact]
    public async Task User_with_missing_details_is_not_marked_as_complete()
    {
        var query = new UserListQuery();
        var user = new AppUser { Id = Guid.NewGuid(), Email = null, FullName = "No Details", City = "Tallinn" };
        _users.GetPageAsync(query, Arg.Any<CancellationToken>()).Returns(([new UserListEntry(user, [Roles.Customer], 0, 0)], 1));

        var dto = Assert.Single((await _service.GetPageAsync(query)).Items);

        Assert.False(dto.HasDetails);
        Assert.Equal(string.Empty, dto.Email);
    }

    // Counterpart of Profile_has_details_and_rentals.
    [Fact]
    public async Task Profile_of_the_empty_user_id_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetProfileAsync(Guid.Empty));
    }

    // Counterpart of Unknown_user_is_not_found.
    [Fact]
    public async Task Profile_of_an_unknown_user_does_not_load_rentals()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetProfileAsync(Guid.NewGuid()));
        await _rentals.DidNotReceiveWithAnyArgs().GetByCustomerAsync(default, default);
    }

    // Counterpart of Role_filter_must_be_a_known_role.
    [Theory]
    [InlineData("")]
    [InlineData("customer")]
    [InlineData(" Customer")]
    [InlineData("Admin,Staff")]
    public void Role_filter_in_the_wrong_case_or_format_is_rejected(string role)
    {
        new UserListQueryValidator().TestValidate(new UserListQuery { Role = role })
            .ShouldHaveValidationErrorFor(x => x.Role)
            .Only();
    }
}
