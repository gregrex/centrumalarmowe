using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Alarm112.Api.Services;

/// <summary>
/// Wydawanie tokenow JWT. Jeden kod obsluguje token deweloperski oraz token konta
/// gracza, dzieki czemu claimy pozostaja identyczne dla walidacji i dla SignalR.
/// </summary>
public sealed class AuthTokenIssuer(IConfiguration configuration)
{
    private readonly string? _signingKey = configuration["Security:Jwt:SigningKey"];
    private readonly string _issuer = configuration["Security:Jwt:Issuer"] ?? "Alarm112.Api";
    private readonly string _audience = configuration["Security:Jwt:Audience"] ?? "Alarm112.Client";

    /// <summary>
    /// Klucz musi miec co najmniej 32 znaki, tak jak pilnuje tego straz produkcyjna.
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_signingKey) && _signingKey.Length >= 32;

    /// <summary>
    /// Wydaje token podmiotowi. Zwraca false, gdy brak klucza albo podmiotu, wiec
    /// endpoint moze uczciwie zglosic 500 zamiast pustego tokena.
    /// </summary>
    public bool TryIssue(
        string subject,
        string? displayName,
        IEnumerable<string> roles,
        TimeSpan lifetime,
        out string accessToken,
        out DateTimeOffset expiresAtUtc)
    {
        accessToken = string.Empty;
        expiresAtUtc = DateTimeOffset.MinValue;

        if (!IsConfigured || string.IsNullOrWhiteSpace(subject))
            return false;

        var identity = subject.Trim();
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, identity),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(displayName) ? identity : displayName.Trim())
        };

        foreach (var role in roles ?? [])
        {
            if (!string.IsNullOrWhiteSpace(role))
                claims.Add(new Claim(ClaimTypes.Role, role.Trim()));
        }

        var expires = DateTime.UtcNow.Add(lifetime);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey!)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            _issuer,
            _audience,
            claims,
            expires: expires,
            signingCredentials: credentials);

        accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        expiresAtUtc = new DateTimeOffset(expires, TimeSpan.Zero);
        return true;
    }
}
