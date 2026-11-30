using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Services;

/// <summary>Looking up accounts for staff: the user list and one user's details and rentals.</summary>
public interface IUserService
{
    Task<PagedResult<UserSummaryDto>> GetPageAsync(UserListQuery query, CancellationToken cancellationToken = default);

    Task<UserProfileDto> GetProfileAsync(Guid id, CancellationToken cancellationToken = default);
}
