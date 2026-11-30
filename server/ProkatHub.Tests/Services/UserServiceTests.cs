using FluentValidation.TestHelper;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Services;

public class UserServiceTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly UserService _service;

    public UserServiceTests() => _service = new UserService(_users, _rentals);

    private static AppUser Customer(Guid id) => new()
    {
        Id = id,
        Email = "mari@example.test",
        FullName = "Mari Tamm",
        PhoneNumber = "+372 5123 4567",
        DateOfBirth = new DateOnly(1995, 4, 12),
        AddressLine = "Narva mnt 7",
        City = "Tallinn",
        PostalCode = "10117",
    };

    [Fact]
    public async Task Page_maps_users_with_roles_and_rental_counts()
    {
        var id = Guid.NewGuid();
        var query = new UserListQuery { Page = 2, PageSize = 5 };
        _users.GetPageAsync(query, Arg.Any<CancellationToken>())
            .Returns(([new UserListEntry(Customer(id), [Roles.Customer], 4, 1)], 6));

        var page = await _service.GetPageAsync(query);

        var user = Assert.Single(page.Items);
        Assert.Equal(id, user.Id);
        Assert.Equal("Tallinn", user.City);
        Assert.True(user.HasDetails);
        Assert.Equal([Roles.Customer], user.Roles);
        Assert.Equal(4, user.RentalCount);
        Assert.Equal(1, user.ActiveRentalCount);
        Assert.Equal(6, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task Profile_has_details_and_rentals()
    {
        var id = Guid.NewGuid();
        _users.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Customer(id), (IReadOnlyList<string>)[Roles.Customer]));
        _rentals.GetByCustomerAsync(id, Arg.Any<CancellationToken>()).Returns(
        [
            new Rental
            {
                Id = 9,
                ItemId = 1,
                Item = new Item { Id = 1, Name = "GoPro HERO13 Black", Brand = "GoPro", Description = "Action camera" },
                CustomerId = id,
                StartDate = new DateOnly(2026, 12, 1),
                EndDate = new DateOnly(2026, 12, 3),
            },
        ]);

        var profile = await _service.GetProfileAsync(id);

        Assert.Equal("10117", profile.PostalCode);
        Assert.Equal(new DateOnly(1995, 4, 12), profile.DateOfBirth);
        Assert.Equal(9, Assert.Single(profile.Rentals).Id);
    }

    [Fact]
    public async Task Unknown_user_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetProfileAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("Customer", true)]
    [InlineData("Staff", true)]
    [InlineData("Wizard", false)]
    public void Role_filter_must_be_a_known_role(string? role, bool valid)
    {
        var result = new UserListQueryValidator().TestValidate(new UserListQuery { Role = role });
        Assert.Equal(valid, result.IsValid);
    }
}
