using FluentValidation.TestHelper;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Validation;

namespace ProkatHub.Tests.Validation;

/// <summary>
/// Login, registration and the staff user list had no validator tests. Each positive test here has its negative
/// counterpart right below it.
/// </summary>
public class AuthAndUserListValidatorTests
{
    private readonly RegisterRequestValidator _register = new();
    private readonly LoginRequestValidator _login = new();
    private readonly UserListQueryValidator _users = new();

    [Fact]
    public void Valid_registration_is_accepted() =>
        _register.TestValidate(new RegisterRequest("mari@example.test", "Secret123", "Mari Tamm")).ShouldNotHaveAnyValidationErrors();

    // Counterpart of Valid_registration_is_accepted.
    [Theory]
    [InlineData("not-an-email", "Secret123", "Mari Tamm", nameof(RegisterRequest.Email))]
    [InlineData("mari@", "Secret123", "Mari Tamm", nameof(RegisterRequest.Email))]
    [InlineData("mari@example.test", "short", "Mari Tamm", nameof(RegisterRequest.Password))]
    [InlineData("mari@example.test", "Secret123", "M", nameof(RegisterRequest.FullName))]
    [InlineData("", "Secret123", "Mari Tamm", nameof(RegisterRequest.Email))]
    public void Registration_with_a_bad_field_is_rejected(string email, string password, string fullName, string field) =>
        _register.TestValidate(new RegisterRequest(email, password, fullName)).ShouldHaveValidationErrorFor(field).Only();

    [Fact]
    public void Registration_fields_at_their_limits_are_accepted() =>
        _register.TestValidate(new RegisterRequest(
                new string('m', 243) + "@example.test", new string('p', 100), new string('n', 120)))
            .ShouldNotHaveAnyValidationErrors();

    // Counterpart of Registration_fields_at_their_limits_are_accepted.
    [Fact]
    public void Registration_fields_over_their_limits_are_rejected()
    {
        var result = _register.TestValidate(new RegisterRequest(
            new string('m', 244) + "@example.test", new string('p', 101), new string('n', 121)));

        result.ShouldHaveValidationErrorFor(x => x.Email);
        result.ShouldHaveValidationErrorFor(x => x.Password);
        result.ShouldHaveValidationErrorFor(x => x.FullName);
    }

    [Fact]
    public void Valid_login_is_accepted() =>
        _login.TestValidate(new LoginRequest("mari@example.test", "x")).ShouldNotHaveAnyValidationErrors();

    // Counterpart of Valid_login_is_accepted.
    [Fact]
    public void Login_without_email_or_password_is_rejected()
    {
        var result = _login.TestValidate(new LoginRequest(null!, ""));

        result.ShouldHaveValidationErrorFor(x => x.Email);
        result.ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Default_user_list_query_is_valid() =>
        _users.TestValidate(new UserListQuery()).ShouldNotHaveAnyValidationErrors();

    // Counterpart of Default_user_list_query_is_valid.
    [Fact]
    public void User_list_query_out_of_range_is_rejected()
    {
        var result = _users.TestValidate(new UserListQuery
        {
            Search = new string('s', 101), Role = "customer", Page = 0, PageSize = 101,
        });

        result.ShouldHaveValidationErrorFor(x => x.Search);
        result.ShouldHaveValidationErrorFor(x => x.Role);
        result.ShouldHaveValidationErrorFor(x => x.Page);
        result.ShouldHaveValidationErrorFor(x => x.PageSize);
    }
}
