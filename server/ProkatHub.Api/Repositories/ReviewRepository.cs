using Microsoft.EntityFrameworkCore;
using ProkatHub.Api.Data;
using ProkatHub.Api.Domain;

namespace ProkatHub.Api.Repositories;

public sealed class ReviewRepository(AppDbContext db) : IReviewRepository
{
    public async Task<IReadOnlyList<Review>> GetForItemAsync(int itemId, CancellationToken cancellationToken = default) =>
        await db.Reviews.AsNoTracking()
            .Include(r => r.Customer)
            .Where(r => r.ItemId == itemId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

    public Task<Review?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.Reviews.Include(r => r.Customer).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<Review?> GetByItemAndCustomerAsync(int itemId, Guid customerId, CancellationToken cancellationToken = default) =>
        db.Reviews.Include(r => r.Customer)
            .FirstOrDefaultAsync(r => r.ItemId == itemId && r.CustomerId == customerId, cancellationToken);

    public Task<bool> HasReturnedRentalAsync(int itemId, Guid customerId, CancellationToken cancellationToken = default) =>
        db.Rentals.AnyAsync(
            r => r.ItemId == itemId && r.CustomerId == customerId && r.Status == RentalStatus.Returned,
            cancellationToken);

    public void Add(Review review) => db.Reviews.Add(review);

    public void Remove(Review review) => db.Reviews.Remove(review);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
}
