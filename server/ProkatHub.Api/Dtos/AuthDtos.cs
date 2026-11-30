namespace ProkatHub.Api.Dtos;

/// <summary>Body of <c>POST /api/auth/register</c>. Rules: <see cref="Validation.RegisterRequestValidator"/>.</summary>
public sealed record RegisterRequest(string Email, string Password, string FullName);

/// <summary>Body of <c>POST /api/auth/login</c>. Rules: <see cref="Validation.LoginRequestValidator"/>.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <param name="HasDetails">True when the phone, date of birth and address are all filled in, so the user can book.</param>
public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    string? AddressLine,
    string? City,
    string? PostalCode,
    bool HasDetails);

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);

/// <summary>
/// Body of <c>PUT /api/auth/me/details</c>: the personal details needed for booking.
/// Rules: <see cref="Validation.UpdateUserDetailsRequestValidator"/>; the customer must be at least 18.
/// </summary>
public sealed record UpdateUserDetailsRequest(
    string FullName,
    string PhoneNumber,
    DateOnly? DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode);
