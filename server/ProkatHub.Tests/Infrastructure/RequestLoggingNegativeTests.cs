using ProkatHub.Api.Infrastructure;

namespace ProkatHub.Tests.Infrastructure;

/// <summary>Negative counterparts of <see cref="RequestLoggingTests"/>.</summary>
public class RequestLoggingNegativeTests
{
    // Counterpart of Access_token_is_hidden_in_the_logged_path.
    // ASP.NET Core decodes query keys, so "access%5Ftoken" is read as access_token and must not reach the log either.
    [Theory]
    [InlineData("/ws/availability?access%5Ftoken=eyJ.secret.sig", "/ws/availability?access%5Ftoken=***")]
    [InlineData("/ws/availability?id=1&ACCESS%5fTOKEN=eyJ.secret.sig&x=2", "/ws/availability?id=1&ACCESS%5fTOKEN=***&x=2")]
    [InlineData("/ws/availability?access_token=a&access_token=b", "/ws/availability?access_token=***&access_token=***")]
    public void Encoded_or_repeated_access_token_is_hidden_too(string path, string expected) =>
        Assert.Equal(expected, RequestLogging.RedactAccessToken(path));

    // Counterpart of Other_paths_are_logged_as_they_are.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Missing_path_is_logged_as_empty_without_crashing(string? path) =>
        Assert.Equal(string.Empty, RequestLogging.RedactAccessToken(path));
}
