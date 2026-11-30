namespace ProkatHub.Api.Domain;

/// <summary>
/// A customer's rating and comment for an item. A customer can review an item only after returning it,
/// and has at most one review per item (editing replaces it).
/// </summary>
public class Review
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    public Guid CustomerId { get; set; }
    public AppUser Customer { get; set; } = null!;

    /// <summary>1 to 5 stars.</summary>
    public int Rating { get; set; }

    public string Comment { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
