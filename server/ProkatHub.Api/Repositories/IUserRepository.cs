using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Repositories;

/// <summary>A user in the staff's list, with their role names and how many rentals they have.</summary>
public sealed record UserListEntry(AppUser User, IReadOnlyList<string> Roles, int RentalCount, int ActiveRentalCount);

public interface IUserRepository
{
    /// <summary>One page of users, newest account first.</summary>
    Task<(IReadOnlyList<UserListEntry> Users, int TotalCount)> GetPageAsync(
        UserListQuery query, CancellationToken cancellationToken = default);

    /// <summary>A user with their role names, or null.</summary>
    Task<(AppUser User, IReadOnlyList<string> Roles)?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
