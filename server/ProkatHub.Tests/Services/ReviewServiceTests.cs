using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

public class ReviewServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid OtherId = Guid.NewGuid();

    private readonly IReviewRepository _reviews = Substitute.For<IReviewRepository>();
    private readonly IItemRepository _items = Substitute.For<IItemRepository>();
    private readonly ReviewService _service;

    public ReviewServiceTests()
    {
        _service = new ReviewService(_reviews, _items, new FixedTimeProvider(Now), NullLogger<ReviewService>.Instance);
        _items.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Item
        {
            Id = 1,
            Name = "GoPro HERO13 Black",
            Brand = "GoPro",
            Description = "Action camera",
        });
    }

    private static Review Review(int id, int rating, Guid customerId, string name) => new()
    {
        Id = id,
        ItemId = 1,
        CustomerId = customerId,
        Customer = new AppUser { Id = customerId, FullName = name },
        Rating = rating,
        Comment = "Good",
        CreatedAt = Now.AddDays(-id),
    };

    [Theory]
    [InlineData("Mari Tamm", "Mari T.")]
    [InlineData("  Jaan  van der  berg ", "Jaan B.")]
    [InlineData("Cher", "Cher")]
    [InlineData("", "Customer")]
    public void Short_name_keeps_the_first_name_and_last_initial(string fullName, string expected) =>
        Assert.Equal(expected, ReviewService.ShortName(fullName));

    [Fact]
    public async Task Summary_counts_stars_and_rounds_the_average()
    {
        _reviews.GetForItemAsync(1, Arg.Any<CancellationToken>()).Returns(
        [
            Review(1, 5, CustomerId, "Mari Tamm"),
            Review(2, 4, OtherId, "Jaan Kask"),
            Review(3, 4, Guid.NewGuid(), "Ott Saar"),
        ]);
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(true);

        var dto = await _service.GetForItemAsync(1, CustomerId, viewerIsCustomer: true);

        Assert.Equal(4.3, dto.AverageRating);
        Assert.Equal(3, dto.ReviewCount);
        Assert.Equal([0, 0, 0, 2, 1], dto.RatingCounts);
        Assert.True(dto.CanReview);
        Assert.NotNull(dto.MyReview);
        Assert.Equal(1, dto.MyReview.Id);
        Assert.Equal("Mari T.", dto.MyReview.AuthorName);
    }

    [Fact]
    public async Task Anonymous_viewer_cannot_review_and_empty_item_has_no_average()
    {
        _reviews.GetForItemAsync(1, Arg.Any<CancellationToken>()).Returns([]);

        var dto = await _service.GetForItemAsync(1, null, viewerIsCustomer: false);

        Assert.Null(dto.AverageRating);
        Assert.False(dto.CanReview);
        Assert.Null(dto.MyReview);
        await _reviews.DidNotReceive().HasReturnedRentalAsync(Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_item_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetForItemAsync(99, null, false));
    }

    [Fact]
    public async Task Saving_without_a_returned_rental_is_forbidden()
    {
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(false);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _service.SaveAsync(1, CustomerId, new SaveReviewRequest(5, "Great")));
        _reviews.DidNotReceive().Add(Arg.Any<Review>());
    }

    [Fact]
    public async Task Saving_the_first_time_adds_a_trimmed_review()
    {
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(true);

        var dto = await _service.SaveAsync(1, CustomerId, new SaveReviewRequest(4, "  Nice camera  "));

        _reviews.Received(1).Add(Arg.Is<Review>(r =>
            r.ItemId == 1 && r.CustomerId == CustomerId && r.Rating == 4 && r.Comment == "Nice camera" && r.CreatedAt == Now));
        await _reviews.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(4, dto.Rating);
        Assert.True(dto.IsMine);
    }

    [Fact]
    public async Task Saving_again_replaces_the_existing_review()
    {
        var existing = Review(7, 2, CustomerId, "Mari Tamm");
        _reviews.HasReturnedRentalAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(true);
        _reviews.GetByItemAndCustomerAsync(1, CustomerId, Arg.Any<CancellationToken>()).Returns(existing);

        var dto = await _service.SaveAsync(1, CustomerId, new SaveReviewRequest(5, null));

        _reviews.DidNotReceive().Add(Arg.Any<Review>());
        Assert.Equal(5, existing.Rating);
        Assert.Equal(string.Empty, existing.Comment);
        Assert.Equal(Now, existing.UpdatedAt);
        Assert.Equal(7, dto.Id);
    }

    [Fact]
    public async Task Only_the_author_or_staff_can_delete()
    {
        var review = Review(3, 4, CustomerId, "Mari Tamm");
        _reviews.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(review);

        await Assert.ThrowsAsync<ForbiddenException>(() => _service.DeleteAsync(3, OtherId, isStaff: false));
        _reviews.DidNotReceive().Remove(Arg.Any<Review>());

        await _service.DeleteAsync(3, OtherId, isStaff: true);
        await _service.DeleteAsync(3, CustomerId, isStaff: false);
        _reviews.Received(2).Remove(review);
    }
}
