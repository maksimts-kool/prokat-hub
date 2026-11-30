using Microsoft.AspNetCore.Identity;

namespace ProkatHub.Api.Domain;

public class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    // Personal details. They are optional at sign-up, but a customer must fill them in before booking.
    // The phone number is IdentityUser.PhoneNumber.
    public DateOnly? DateOfBirth { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }

    public List<Rental> Rentals { get; set; } = [];
    public List<Review> Reviews { get; set; } = [];

    /// <summary>True when every detail needed for booking is filled in.</summary>
    public bool HasDetails =>
        !string.IsNullOrWhiteSpace(PhoneNumber)
        && DateOfBirth is not null
        && !string.IsNullOrWhiteSpace(AddressLine)
        && !string.IsNullOrWhiteSpace(City)
        && !string.IsNullOrWhiteSpace(PostalCode);
}
