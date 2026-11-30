namespace ProkatHub.Api.Dtos;

/// <summary>Query of <c>GET /api/users</c>. Rules: <see cref="Validation.UserListQueryValidator"/>.</summary>
public sealed record UserListQuery
{
    /// <summary>Part of the name, email or phone number.</summary>
    public string? Search { get; init; }

    /// <summary>Only users with this role, e.g. <c>Customer</c>.</summary>
    public string? Role { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? NormalizedSearch() => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
}

/// <summary>One row of the staff's user list.</summary>
/// <param name="ActiveRentalCount">Rentals that are Booked, Issued or Overdue.</param>
public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    string? PhoneNumber,
    string? City,
    bool HasDetails,
    DateTimeOffset CreatedAt,
    int RentalCount,
    int ActiveRentalCount);

/// <summary>A user's full details and rentals, newest first, for staff.</summary>
public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    string? AddressLine,
    string? City,
    string? PostalCode,
    bool HasDetails,
    DateTimeOffset CreatedAt,
    IReadOnlyList<RentalDto> Rentals);
