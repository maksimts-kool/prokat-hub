using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ProkatHub.Worker.Api;
using ProkatHub.Worker.Overdue;

namespace ProkatHub.Tests.Worker;

/// <summary>Negative counterparts of <see cref="OverdueProcessorTests"/>.</summary>
public class OverdueProcessorNegativeTests
{
    private readonly IProkatHubApiClient _api = Substitute.For<IProkatHubApiClient>();
    private readonly OverdueProcessor _processor;

    public OverdueProcessorNegativeTests() => _processor = new OverdueProcessor(_api, NullLogger<OverdueProcessor>.Instance);

    private static OverdueRental Rental(int id, string status) => new(id, $"Item {id}", new DateOnly(2026, 11, 15), status);

    // Counterpart of Marks_every_overdue_rental_late_and_counts_new_and_updated_ones.
    [Fact]
    public async Task Rentals_the_api_refuses_are_not_counted_as_marked()
    {
        _api.GetOverdueRentalsAsync(Arg.Any<CancellationToken>()).Returns([Rental(1, "Issued"), Rental(2, "Overdue")]);
        _api.MarkLateAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Throws(new ProkatHubApiException(HttpStatusCode.Conflict, "Rental is Returned."));

        var result = await _processor.RunAsync(CancellationToken.None);

        Assert.Equal(new OverdueRunResult(Found: 2, NewlyOverdue: 0, FeesUpdated: 0, Failed: 2), result);
    }

    // Counterpart of No_overdue_rentals_is_an_empty_run.
    [Fact]
    public async Task Overdue_list_that_cannot_be_read_ends_the_run()
    {
        _api.GetOverdueRentalsAsync(Arg.Any<CancellationToken>())
            .Throws(new ProkatHubApiException(HttpStatusCode.InternalServerError, "Server error"));

        await Assert.ThrowsAsync<ProkatHubApiException>(() => _processor.RunAsync(CancellationToken.None));
        await _api.DidNotReceive().MarkLateAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    // Counterpart of A_rental_the_api_refuses_is_counted_as_failed_and_the_run_goes_on.
    [Fact]
    public async Task Rental_that_no_longer_exists_is_counted_as_failed()
    {
        _api.GetOverdueRentalsAsync(Arg.Any<CancellationToken>()).Returns([Rental(404, "Issued")]);
        _api.MarkLateAsync(404, Arg.Any<CancellationToken>())
            .Throws(new ProkatHubApiException(HttpStatusCode.NotFound, "Rental 404 was not found."));

        var result = await _processor.RunAsync(CancellationToken.None);

        Assert.Equal(new OverdueRunResult(Found: 1, NewlyOverdue: 0, FeesUpdated: 0, Failed: 1), result);
    }

    // Counterpart of An_auth_error_ends_the_run.
    [Fact]
    public async Task Unauthorized_mark_late_ends_the_run_too()
    {
        _api.GetOverdueRentalsAsync(Arg.Any<CancellationToken>()).Returns([Rental(1, "Issued"), Rental(2, "Issued")]);
        _api.MarkLateAsync(1, Arg.Any<CancellationToken>())
            .Throws(new ProkatHubApiException(HttpStatusCode.Unauthorized, "Unauthorized"));

        await Assert.ThrowsAsync<ProkatHubApiException>(() => _processor.RunAsync(CancellationToken.None));
        await _api.DidNotReceive().MarkLateAsync(2, Arg.Any<CancellationToken>());
    }
}

/// <summary>
/// Negative counterparts of <see cref="ProkatHubApiClientTests"/>: the API answers with errors or bodies the worker
/// can't use, and the client turns each into a <see cref="ProkatHubApiException"/> instead of crashing.
/// </summary>
public class ProkatHubApiClientNegativeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

    private readonly ScriptedApi _api = new();
    private readonly SettableTimeProvider _time = new(Now);
    private readonly AccessTokenCache _tokens;

    public ProkatHubApiClientNegativeTests() => _tokens = new AccessTokenCache(_time);

    private ProkatHubApiClient NewClient() => new(
        new HttpClient(_api) { BaseAddress = new Uri("http://api:8080/") },
        _tokens,
        Options.Create(new ProkatHubApiOptions { BaseUrl = "http://api:8080", Email = "service@prokathub.test", Password = "Service12345" }),
        NullLogger<ProkatHubApiClient>.Instance);

    // Counterpart of Logs_in_as_the_service_account_and_sends_the_token.
    [Fact]
    public async Task Login_answer_without_an_access_token_is_an_auth_error()
    {
        _api.Login = () => Json(new { expiresAt = Now.AddHours(1) });

        var ex = await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().GetOverdueRentalsAsync(CancellationToken.None));

        Assert.True(ex.IsAuthError);
        Assert.Equal(["POST /api/auth/login"], _api.Calls);
    }

    // Counterpart of Reuses_the_token_across_runs_until_it_is_about_to_expire.
    [Fact]
    public async Task Expired_token_is_never_sent_again()
    {
        await NewClient().GetOverdueRentalsAsync(CancellationToken.None);
        _time.Now = Now.AddHours(5);

        await NewClient().GetOverdueRentalsAsync(CancellationToken.None);

        Assert.Equal(2, _api.Logins);
        Assert.Equal(["Bearer token-1", "Bearer token-2"], _api.AuthorizationHeaders);
    }

    // Counterpart of A_401_with_the_cached_token_logs_in_again_once_and_retries.
    [Fact]
    public async Task A_401_after_logging_in_again_fails_without_a_third_login()
    {
        await NewClient().GetOverdueRentalsAsync(CancellationToken.None);
        _api.RejectAllTokens = true;

        var ex = await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().MarkLateAsync(5, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Equal(2, _api.Logins);
    }

    // Counterpart of A_401_with_a_fresh_token_fails_without_logging_in_again.
    [Fact]
    public async Task A_403_is_an_auth_error_and_does_not_log_in_again()
    {
        _api.Overdue = () => Problem(HttpStatusCode.Forbidden, "Forbidden", "Not allowed.");

        var ex = await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().GetOverdueRentalsAsync(CancellationToken.None));

        Assert.True(ex.IsAuthError);
        Assert.Equal(1, _api.Logins);
    }

    // Counterpart of A_failed_login_throws_an_auth_error.
    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{\"accessToken\": 42}")]
    public async Task Login_answer_that_is_not_the_expected_json_is_an_api_error_not_a_crash(string body)
    {
        _api.Login = () => Raw(HttpStatusCode.OK, body);

        await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().GetOverdueRentalsAsync(CancellationToken.None));
    }

    // Counterpart of Error_responses_include_the_problem_details_in_the_message.
    [Theory]
    [InlineData("<html><body>502 Bad Gateway</body></html>")]
    [InlineData("")]
    [InlineData("\"just a string\"")]
    public async Task Error_response_without_problem_details_still_gives_a_readable_error(string body)
    {
        _api.MarkLate = () => Raw(HttpStatusCode.BadGateway, body);

        var ex = await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().MarkLateAsync(5, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, ex.StatusCode);
        Assert.Equal("POST /api/rentals/5/mark-late responded 502", ex.Message);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("{\"id\": \"five\"}")]
    public async Task Success_response_with_a_broken_body_is_an_api_error_not_a_crash(string body)
    {
        _api.Overdue = () => Raw(HttpStatusCode.OK, body);
        _api.MarkLate = () => Raw(HttpStatusCode.OK, body);

        await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().GetOverdueRentalsAsync(CancellationToken.None));
        await Assert.ThrowsAsync<ProkatHubApiException>(() => NewClient().MarkLateAsync(5, CancellationToken.None));
    }

    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

    private static HttpResponseMessage Raw(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Problem(HttpStatusCode status, string title, string detail) =>
        new(status) { Content = JsonContent.Create(new { title, detail, status = (int)status }) };

    private sealed class SettableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Answers the worker's three calls; each answer can be replaced by a test.</summary>
    private sealed class ScriptedApi : HttpMessageHandler
    {
        public ScriptedApi()
        {
            Login = () => Json(new { accessToken = $"token-{Logins}", expiresAt = Now.AddHours(1) });
            Overdue = () => Json(Array.Empty<object>());
            MarkLate = () => Json(new { id = 5, status = "Overdue", lateDays = 1, lateFeeTotal = 60m });
        }

        public Func<HttpResponseMessage> Login { get; set; }
        public Func<HttpResponseMessage> Overdue { get; set; }
        public Func<HttpResponseMessage> MarkLate { get; set; }
        public bool RejectAllTokens { get; set; }
        public int Logins { get; private set; }
        public List<string> Calls { get; } = [];
        public List<string?> AuthorizationHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add($"{request.Method} {path}");
            if (path == "/api/auth/login")
            {
                Logins++;
                return Task.FromResult(Login());
            }

            AuthorizationHeaders.Add(request.Headers.Authorization?.ToString());
            if (RejectAllTokens)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            }

            return Task.FromResult(path switch
            {
                "/api/rentals/overdue" => Overdue(),
                "/api/rentals/5/mark-late" => MarkLate(),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            });
        }
    }
}
