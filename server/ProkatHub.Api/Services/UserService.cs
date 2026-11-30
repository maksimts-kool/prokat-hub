using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Mapping;
using ProkatHub.Api.Repositories;

namespace ProkatHub.Api.Services;

public sealed class UserService(IUserRepository users, IRentalRepository rentals) : IUserService
{
    public async Task<PagedResult<UserSummaryDto>> GetPageAsync(
        UserListQuery query, CancellationToken cancellationToken = default)
    {
        var (page, totalCount) = await users.GetPageAsync(query, cancellationToken);
        var dtos = page.Select(e => new UserSummaryDto(
                e.User.Id,
                e.User.Email ?? string.Empty,
                e.User.FullName,
                e.Roles,
                e.User.PhoneNumber,
                e.User.City,
                e.User.HasDetails,
                e.User.CreatedAt,
                e.RentalCount,
                e.ActiveRentalCount))
            .ToList();
        return new PagedResult<UserSummaryDto>(dtos, query.Page, query.PageSize, totalCount);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var found = await users.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"User {id} was not found.");
        var (user, roles) = found;
        var userRentals = await rentals.GetByCustomerAsync(id, cancellationToken);

        return new UserProfileDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            roles,
            user.PhoneNumber,
            user.DateOfBirth,
            user.AddressLine,
            user.City,
            user.PostalCode,
            user.HasDetails,
            user.CreatedAt,
            userRentals.Select(RentalMapper.ToDto).ToList());
    }
}
