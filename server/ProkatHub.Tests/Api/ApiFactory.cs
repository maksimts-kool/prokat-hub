using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ProkatHub.Api.Auth;
using ProkatHub.Api.Infrastructure;

namespace ProkatHub.Tests.Api;

/// <summary>
/// The real API in memory, without a database. Requests with wrong data must be rejected before they reach the
/// database: the connection string points at a closed port, so a request that gets that far fails with 500
/// and the test sees it.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<GlobalExceptionHandler>
{
    public const string SigningKey = "negative-tests-signing-key-0123456789abcdef";
    private const string Issuer = "prokat-hub-api";
    private const string Audience = "prokat-hub";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:InitializeOnStartup", "false");
        builder.UseSetting("ConnectionStrings:Default", "Server=127.0.0.1;Port=1;Database=none;User=none;Connect Timeout=1");
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
    }

    /// <summary>A bearer token like the API issues, with the given roles.</summary>
    /// <param name="signingKey">Another key gives a token the API must not trust.</param>
    /// <param name="expires">A time in the past gives an expired token.</param>
    /// <param name="withUserId">False leaves out the <c>sub</c> claim the API reads the user id from.</param>
    public static string Token(
        string[] roles, string signingKey = SigningKey, DateTime? expires = null, bool withUserId = true)
    {
        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Name, "Test User") };
        if (withUserId)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()));
        }

        claims.AddRange(roles.Select(role => new Claim(AuthConstants.RoleClaimType, role)));
        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(30);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = expiresAt.AddHours(-1),
            NotBefore = expiresAt.AddHours(-1),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        });
    }
}
