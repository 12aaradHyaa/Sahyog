using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Infrastructure.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";

    /// <summary>Secret signing key, at least 32 characters. Never commit a real one.</summary>
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "Sahyog";
    public string Audience { get; set; } = "Sahyog";

    /// <summary>How long a login lasts. Long, because many users find logging in again difficult.</summary>
    public int ExpiryDays { get; set; } = 7;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}

/// <summary>Short claim names used inside the token (and read by the Angular app).</summary>
public static class TokenClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Name = "name";
    public const string Role = "role";
}

/// <summary>
/// Creates the JWT "entry pass" returned after login. The Angular app sends it back in the
/// Authorization header on every request. It only carries the user id, name and roles:
/// anything that can change (blocked, organisation verified) is read from the database.
/// Roles are the exception: they are trusted from the token until it expires (see CurrentUser.IsAdmin).
///
/// The token is signed, not encrypted: anyone can read what is inside, but nobody can change it
/// without our secret key. There is no server-side list of tokens, so logging out only deletes the
/// token in the browser; a copied token stays valid until it expires (no revocation in Version 1).
/// </summary>
public class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public (string Token, DateTime ExpiresAt) CreateToken(AppUser user, IEnumerable<string> roles)
    {
        var opts = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddDays(opts.ExpiryDays);

        var claims = new List<Claim>
        {
            new(TokenClaims.UserId, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(TokenClaims.Name, user.DisplayName),
        };
        claims.AddRange(roles.Select(r => new Claim(TokenClaims.Role, r)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opts.Issuer,
            Audience = opts.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,
            IssuedAt = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(opts.SigningKey, SecurityAlgorithms.HmacSha256),
        });

        return (token, expires);
    }
}
