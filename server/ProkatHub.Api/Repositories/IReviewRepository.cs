using ProkatHub.Api.Domain;

namespace ProkatHub.Api.Repositories;

public interface IReviewRepository
{
    /// <summary>An item's reviews with their authors, newest first.</summary>
    Task<IReadOnlyList<Review>> GetForItemAsync(int itemId, CancellationToken cancellationToken = default);

    /// <summary>A tracked review with its author, or null.</summary>
    Task<Review?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>The customer's tracked review of the item, with its author, or null.</summary>
    Task<Review?> GetByItemAndCustomerAsync(int itemId, Guid customerId, CancellationToken cancellationToken = default);

    /// <summary>True when the customer has a Returned rental of the item.</summary>
    Task<bool> HasReturnedRentalAsync(int itemId, Guid customerId, CancellationToken cancellationToken = default);

    void Add(Review review);

    void Remove(Review review);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
