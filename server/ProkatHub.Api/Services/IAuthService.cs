using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Services;

public interface IAuthService
{
    /// <summary>Creates a Customer account and returns a token for it.</summary>
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Saves the user's personal details. The user must be at least 18.</summary>
    Task<UserDto> UpdateDetailsAsync(Guid userId, UpdateUserDetailsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Throws a 409 when the user has not filled in the details needed for booking.</summary>
    Task EnsureCanBookAsync(Guid userId, CancellationToken cancellationToken = default);
}
