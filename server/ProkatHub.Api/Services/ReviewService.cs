using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Validation;

namespace ProkatHub.Api.Services;

public sealed class ReviewService(
    IReviewRepository reviews,
    IItemRepository items,
    TimeProvider timeProvider,
    ILogger<ReviewService> logger) : IReviewService
{
    public async Task<ItemReviewsDto> GetForItemAsync(
        int itemId, Guid? viewerId, bool viewerIsCustomer, CancellationToken cancellationToken = default)
    {
        _ = await items.GetByIdAsync(itemId, cancellationToken) ?? throw ItemNotFound(itemId);

        var itemReviews = await reviews.GetForItemAsync(itemId, cancellationToken);
        var dtos = itemReviews.Select(r => ToDto(r, viewerId)).ToList();

        var counts = new int[5];
        foreach (var review in itemReviews)
        {
            // The database allows only 1–5; anything else is not counted rather than crashing the page.
            if (review.Rating is >= 1 and <= 5)
            {
                counts[review.Rating - 1]++;
            }
        }

        double? average = itemReviews.Count == 0 ? null : Math.Round(itemReviews.Average(r => r.Rating), 1);

        var canReview = viewerId is { } id && viewerIsCustomer
            && await reviews.HasReturnedRentalAsync(itemId, id, cancellationToken);

        return new ItemReviewsDto(
            itemId, average, itemReviews.Count, counts, dtos, canReview, dtos.FirstOrDefault(r => r.IsMine));
    }

    public async Task<ReviewDto> SaveAsync(
        int itemId, Guid customerId, SaveReviewRequest request, CancellationToken cancellationToken = default)
    {
        // SaveReviewRequestValidator checks these for API requests; this keeps other callers from saving bad ones.
        if (request.Rating is not (>= 1 and <= 5))
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                [nameof(SaveReviewRequest.Rating)] = ["Rating must be from 1 to 5."],
            });
        }

        if (request.Comment?.Length > SaveReviewRequestValidator.CommentMaxLength)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                [nameof(SaveReviewRequest.Comment)] = [$"The comment must be at most {SaveReviewRequestValidator.CommentMaxLength} characters."],
            });
        }

        _ = await items.GetByIdAsync(itemId, cancellationToken) ?? throw ItemNotFound(itemId);

        if (!await reviews.HasReturnedRentalAsync(itemId, customerId, cancellationToken))
        {
            throw new ForbiddenException("You can review an item only after you have rented and returned it.");
        }

        var now = timeProvider.GetUtcNow();
        var rating = request.Rating.Value;
        var comment = request.Comment?.Trim() ?? string.Empty;

        var review = await reviews.GetByItemAndCustomerAsync(itemId, customerId, cancellationToken);
        if (review is null)
        {
            review = new Review
            {
                ItemId = itemId,
                CustomerId = customerId,
                Rating = rating,
                Comment = comment,
                CreatedAt = now,
            };
            reviews.Add(review);
            await reviews.SaveChangesAsync(cancellationToken);
            // Load the author for the name in the response.
            review = await reviews.GetByIdAsync(review.Id, cancellationToken) ?? review;
            logger.LogInformation("Customer {CustomerId} reviewed item {ItemId} with {Rating} stars", customerId, itemId, rating);
        }
        else
        {
            review.Rating = rating;
            review.Comment = comment;
            review.UpdatedAt = now;
            await reviews.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Customer {CustomerId} edited their review of item {ItemId}", customerId, itemId);
        }

        return ToDto(review, customerId);
    }

    public async Task DeleteAsync(int reviewId, Guid userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var review = await reviews.GetByIdAsync(reviewId, cancellationToken)
            ?? throw new NotFoundException($"Review {reviewId} was not found.");

        if (review.CustomerId != userId && !isStaff)
        {
            throw new ForbiddenException("You can delete only your own reviews.");
        }

        reviews.Remove(review);
        await reviews.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted review {ReviewId} of item {ItemId}", userId, reviewId, review.ItemId);
    }

    /// <summary>"Mari Tamm" → "Mari T.", so reviews don't show full names.</summary>
    public static string ShortName(string? fullName)
    {
        var parts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "Customer",
            1 => parts[0],
            _ => $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.",
        };
    }

    private static ReviewDto ToDto(Review review, Guid? viewerId) => new(
        review.Id,
        review.Rating,
        review.Comment,
        ShortName(review.Customer?.FullName ?? string.Empty),
        review.CreatedAt,
        review.UpdatedAt,
        viewerId == review.CustomerId);

    private static NotFoundException ItemNotFound(int itemId) => new($"Item {itemId} was not found.");
}
