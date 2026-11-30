namespace ProkatHub.Api.Dtos;

/// <param name="AuthorName">The reviewer's first name and last initial, e.g. "Mari T.".</param>
/// <param name="IsMine">True when the signed-in user wrote this review.</param>
public sealed record ReviewDto(
    int Id,
    int Rating,
    string Comment,
    string AuthorName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    bool IsMine);

/// <summary>All reviews of an item, newest first, with the rating summary.</summary>
/// <param name="AverageRating">Average stars rounded to one decimal, or null when there are no reviews.</param>
/// <param name="RatingCounts">How many reviews gave 1, 2, 3, 4 and 5 stars (index 0 is 1 star).</param>
/// <param name="CanReview">
/// True when the signed-in customer has returned this item, so they may write (or edit) a review.
/// </param>
/// <param name="MyReview">The signed-in user's own review of this item, if any.</param>
public sealed record ItemReviewsDto(
    int ItemId,
    double? AverageRating,
    int ReviewCount,
    IReadOnlyList<int> RatingCounts,
    IReadOnlyList<ReviewDto> Reviews,
    bool CanReview,
    ReviewDto? MyReview);

/// <summary>Body of <c>PUT /api/items/{itemId}/reviews/mine</c>. Rules: <see cref="Validation.SaveReviewRequestValidator"/>.</summary>
public sealed record SaveReviewRequest(int? Rating, string? Comment);
