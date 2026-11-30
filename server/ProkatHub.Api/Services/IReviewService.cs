using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Services;

public interface IReviewService
{
    /// <summary>
    /// An item's reviews and rating summary. <paramref name="viewerId"/> is the signed-in user, if any;
    /// only a customer (<paramref name="viewerIsCustomer"/>) who returned the item can review it.
    /// </summary>
    Task<ItemReviewsDto> GetForItemAsync(
        int itemId, Guid? viewerId, bool viewerIsCustomer, CancellationToken cancellationToken = default);

    /// <summary>Creates the customer's review of the item, or replaces it if they already wrote one.</summary>
    Task<ReviewDto> SaveAsync(
        int itemId, Guid customerId, SaveReviewRequest request, CancellationToken cancellationToken = default);

    /// <summary>Deletes a review. Its author or staff may delete it.</summary>
    Task DeleteAsync(int reviewId, Guid userId, bool isStaff, CancellationToken cancellationToken = default);
}
