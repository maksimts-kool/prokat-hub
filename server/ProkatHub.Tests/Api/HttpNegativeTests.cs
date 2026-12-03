using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ProkatHub.Api.Domain;

namespace ProkatHub.Tests.Api;

/// <summary>
/// Negative tests through HTTP: wrong or badly formatted requests to the real API. Each passes when the API rejects
/// the request with the expected 4xx status. A 500 means the API crashed on the input instead of rejecting it.
/// </summary>
public class HttpNegativeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ValidItem =
        """{"categoryId":1,"name":"Sony A7 IV","brand":"Sony","description":"Camera","imageUrls":[],"dailyPrice":25,"deposit":300,"lateFeePerDay":10""";

    private const string ValidDetails =
        """{"fullName":"Mari Tamm","phoneNumber":"+372 5123 4567","dateOfBirth":"1995-04-12","addressLine":"Narva mnt 7","city":"Tallinn","postalCode":"10117" """;

    private async Task<HttpResponseMessage> SendAsync(string method, string url, string? role, string? body, string? token = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        token ??= role is null ? null : ApiFactory.Token([role]);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await factory.CreateClient().SendAsync(request);
    }

    private static async Task ShouldBeRejected(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode != HttpStatusCode.InternalServerError, $"The API crashed (500) instead of rejecting the request: {body}");
        Assert.True(expected == response.StatusCode, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
    }

    [Theory]
    // Catalogue query string
    [InlineData("GET", "/api/items?page=abc", null, null, 400)]
    [InlineData("GET", "/api/items?page=0", null, null, 400)]
    [InlineData("GET", "/api/items?pageSize=1000", null, null, 400)]
    [InlineData("GET", "/api/items?categoryId=99999999999", null, null, 400)]
    [InlineData("GET", "/api/items?minPrice=cheap", null, null, 400)]
    [InlineData("GET", "/api/items?minPrice=-5", null, null, 400)]
    [InlineData("GET", "/api/items?minPrice=1,5", null, null, 400)]
    [InlineData("GET", "/api/items?maxPrice=1e3", null, null, 400)]
    [InlineData("GET", "/api/items?minPrice=50&maxPrice=10", null, null, 400)]
    [InlineData("GET", "/api/items?sort=rating", null, null, 400)]
    [InlineData("GET", "/api/items?from=2027-13-45&to=2027-12-01", null, null, 400)]
    [InlineData("GET", "/api/items?from=01.12.2027&to=05.12.2027", null, null, 400)]
    [InlineData("GET", "/api/items?from=12/01/2027&to=12/05/2027", null, null, 400)]
    [InlineData("GET", "/api/items?from=2027-12-01T10:00&to=2027-12-05", null, null, 400)]
    [InlineData("GET", "/api/items?from=2027-01-01", null, null, 400)]
    [InlineData("GET", "/api/items?from=2027-01-05&to=2027-01-01", null, null, 400)]
    [InlineData("GET", "/api/items/abc", null, null, 404)]
    [InlineData("GET", "/api/items/1.5", null, null, 404)]
    [InlineData("GET", "/api/items/1/availability", null, null, 400)]
    [InlineData("GET", "/api/items/1/availability?from=tomorrow&to=later", null, null, 400)]
    [InlineData("GET", "/api/items/1/availability?from=2027-01-01&to=2029-01-01", null, null, 400)]
    [InlineData("GET", "/api/items/abc/reviews", null, null, 404)]
    [InlineData("GET", "/api/categories/abc", null, null, 404)]
    // Price quote
    [InlineData("GET", "/api/rentals/quote", null, null, 400)]
    [InlineData("GET", "/api/rentals/quote?itemId=-1&from=2027-01-01&to=2027-01-02", null, null, 400)]
    [InlineData("GET", "/api/rentals/quote?itemId=one&from=2027-01-01&to=2027-01-02", null, null, 400)]
    [InlineData("GET", "/api/rentals/quote?itemId=1&from=2027-01-05&to=2027-01-01", null, null, 400)]
    // Register and login bodies
    [InlineData("POST", "/api/auth/register", null, "{", 400)]
    [InlineData("POST", "/api/auth/register", null, "null", 400)]
    [InlineData("POST", "/api/auth/register", null, "[]", 400)]
    [InlineData("POST", "/api/auth/register", null, "", 400)]
    [InlineData("POST", "/api/auth/register", null, """{"email":5,"password":"Secret123","fullName":"Mari Tamm"}""", 400)]
    [InlineData("POST", "/api/auth/register", null, """{"email":"mari@example.test","password":"short","fullName":"Mari Tamm"}""", 400)]
    [InlineData("POST", "/api/auth/login", null, """{"email":"","password":""}""", 400)]
    [InlineData("POST", "/api/auth/login", null, """{"email":"not-an-email","password":"x"}""", 400)]
    [InlineData("POST", "/api/auth/login", null, """{"email":["a@b.c"],"password":"x"}""", 400)]
    // Catalogue edits (Admin)
    [InlineData("POST", "/api/items", Roles.Admin, ValidItem + ""","specifications":[null]}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, ValidItem + ""","specifications":[{"key":"CPU","value":"M4"}]}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, """{"categoryId":1,"name":"Sony","brand":"Sony","description":"Camera","dailyPrice":"25","deposit":300,"lateFeePerDay":10}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, """{"categoryId":1.5,"name":"Sony","brand":"Sony","description":"Camera","dailyPrice":25,"deposit":300,"lateFeePerDay":10}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, """{"categoryId":1,"name":"Sony","brand":"Sony","description":"Camera","dailyPrice":1e400,"deposit":300,"lateFeePerDay":10}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, """{"categoryId":1,"name":"Sony","brand":"Sony","description":"Camera","dailyPrice":25.005,"deposit":300,"lateFeePerDay":10}""", 400)]
    [InlineData("POST", "/api/items", Roles.Admin, """{"categoryId":1,"name":"Sony","brand":"Sony","description":"Camera","imageUrls":["javascript:alert(1)"],"dailyPrice":25,"deposit":300,"lateFeePerDay":10}""", 400)]
    [InlineData("PUT", "/api/items/1", Roles.Admin, "{}", 400)]
    [InlineData("PUT", "/api/items/abc", Roles.Admin, ValidItem + "}", 404)]
    [InlineData("POST", "/api/categories", Roles.Admin, """{"name":"","slug":"Bad Slug"}""", 400)]
    [InlineData("POST", "/api/categories", Roles.Admin, """{"name":"Drones","slug":"drones","description":42}""", 400)]
    [InlineData("GET", "/api/reports/popular-items?top=0", Roles.Admin, null, 400)]
    [InlineData("GET", "/api/reports/popular-items?from=2026-11-30&to=2026-11-01", Roles.Admin, null, 400)]
    [InlineData("GET", "/api/reports/popular-items?from=2026-11-01", Roles.Admin, null, 400)]
    // Desk (Staff)
    [InlineData("GET", "/api/rentals?status=Flying", Roles.Staff, null, 400)]
    [InlineData("GET", "/api/rentals?page=0", Roles.Staff, null, 400)]
    [InlineData("GET", "/api/rentals?from=2026-12-05&to=2026-12-01", Roles.Staff, null, 400)]
    [InlineData("PATCH", "/api/rentals/1/status", Roles.Staff, "{}", 400)]
    [InlineData("PATCH", "/api/rentals/1/status", Roles.Staff, """{"status":"Flying"}""", 400)]
    [InlineData("PATCH", "/api/rentals/1/status", Roles.Staff, """{"status":42}""", 400)]
    [InlineData("PATCH", "/api/rentals/1/status", Roles.Staff, """{"status":true}""", 400)]
    [InlineData("PATCH", "/api/rentals/abc/status", Roles.Staff, """{"status":"Issued"}""", 404)]
    [InlineData("GET", "/api/users?role=Wizard", Roles.Staff, null, 400)]
    [InlineData("GET", "/api/users?pageSize=0", Roles.Staff, null, 400)]
    [InlineData("GET", "/api/users/not-a-guid", Roles.Staff, null, 404)]
    // Customer
    [InlineData("POST", "/api/rentals", Roles.Customer, "{}", 400)]
    [InlineData("POST", "/api/rentals", Roles.Customer, """{"itemId":"1","from":"2027-01-01","to":"2027-01-02"}""", 400)]
    [InlineData("POST", "/api/rentals", Roles.Customer, """{"itemId":1,"from":"2027-02-30","to":"2027-03-01"}""", 400)]
    [InlineData("POST", "/api/rentals", Roles.Customer, """{"itemId":1,"from":"2027-01-05","to":"2027-01-01"}""", 400)]
    [InlineData("POST", "/api/rentals", Roles.Customer, """{"itemId":1,"from":"2027-01-01T10:00:00Z","to":"2027-01-02"}""", 400)]
    [InlineData("PUT", "/api/auth/me/details", Roles.Customer, ValidDetails + ""","phoneNumber":"call me"}""", 400)]
    [InlineData("PUT", "/api/auth/me/details", Roles.Customer, """{"fullName":"Mari Tamm","phoneNumber":"+372 5123 4567","dateOfBirth":"12.04.1995","addressLine":"Narva mnt 7","city":"Tallinn","postalCode":"10117"}""", 400)]
    [InlineData("PUT", "/api/auth/me/details", Roles.Customer, """{"fullName":"Mari Tamm","phoneNumber":"+372 5123 4567","dateOfBirth":"1850-01-01","addressLine":"Narva mnt 7","city":"Tallinn","postalCode":"#10117"}""", 400)]
    [InlineData("PUT", "/api/items/1/reviews/mine", Roles.Customer, """{"rating":6}""", 400)]
    [InlineData("PUT", "/api/items/1/reviews/mine", Roles.Customer, """{"rating":"five"}""", 400)]
    [InlineData("PUT", "/api/items/1/reviews/mine", Roles.Customer, """{"comment":"No stars given"}""", 400)]
    public async Task Wrong_or_badly_formatted_request_is_rejected(string method, string url, string? role, string? body, int expected)
    {
        using var response = await SendAsync(method, url, role, body);

        await ShouldBeRejected(response, (HttpStatusCode)expected);
    }

    // Positive counterpart of the date and amount format cases above: values in the right format are read, so the
    // request gets as far as the range rules, which name the field that is out of order.
    [Theory]
    [InlineData("/api/items?from=2027-12-05&to=2027-12-01", "From", "From must not be after To.")]
    [InlineData("/api/items?minPrice=50.5&maxPrice=10", "MinPrice", "MinPrice must not be greater than MaxPrice.")]
    [InlineData("/api/items?minPrice=-0.5", "MinPrice", null)]
    public async Task Dates_and_amounts_in_the_right_format_are_read(string url, string field, string? message)
    {
        using var response = await SendAsync("GET", url, null, null);

        await ShouldBeRejected(response, HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain(errors, e => e!.Contains("not a valid"));
        if (message is not null)
        {
            Assert.Contains(message, errors);
        }
    }

    [Fact]
    public async Task Body_that_is_not_json_is_rejected_as_unsupported()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = new StringContent("email=mari@example.test&password=x", Encoding.UTF8, "application/x-www-form-urlencoded"),
        };

        using var response = await factory.CreateClient().SendAsync(request);

        await ShouldBeRejected(response, HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Every_invalid_field_is_named_in_the_answer()
    {
        using var response = await SendAsync(
            "POST", "/api/auth/register", null, """{"email":"not-an-email","password":"short","fullName":"M"}""");

        await ShouldBeRejected(response, HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var fields = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("Email", fields);
        Assert.Contains("Password", fields);
        Assert.Contains("FullName", fields);
    }

    [Theory]
    [InlineData(null, 401)]
    [InlineData(Roles.Customer, 403)]
    [InlineData(Roles.Staff, 403)]
    public async Task Catalogue_edit_without_the_admin_role_is_rejected(string? role, int expected)
    {
        using var response = await SendAsync("POST", "/api/items", role, ValidItem + "}");

        await ShouldBeRejected(response, (HttpStatusCode)expected);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var forged = ApiFactory.Token([Roles.Admin], signingKey: "someone-elses-signing-key-0123456789abcdef");

        using var response = await SendAsync("GET", "/api/reports/popular-items", null, null, forged);

        await ShouldBeRejected(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var expired = ApiFactory.Token([Roles.Admin], expires: DateTime.UtcNow.AddHours(-2));

        using var response = await SendAsync("GET", "/api/reports/popular-items", null, null, expired);

        await ShouldBeRejected(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("a.b.c")]
    [InlineData("")]
    public async Task Malformed_token_is_rejected(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/rentals/my");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

        using var response = await factory.CreateClient().SendAsync(request);

        await ShouldBeRejected(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_without_a_user_id_is_rejected_before_the_change_is_made()
    {
        var token = ApiFactory.Token([Roles.Staff], withUserId: false);

        using var response = await SendAsync("PATCH", "/api/rentals/1/status", null, """{"status":"Issued"}""", token);

        await ShouldBeRejected(response, HttpStatusCode.Unauthorized);
    }
}
