using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PrintFlow.BuildingBlocks.Security;

namespace PrintFlow.Identity.Application;

public sealed record IssuedToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>Issues the stateless session JWT that every other service validates with the shared signing key.</summary>
public sealed class JwtTokenService(JwtOptions options)
{
    public IssuedToken Issue(AccountInfo account)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Name, account.DisplayName)
        };
        claims.AddRange(account.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var expires = DateTime.UtcNow.AddDays(options.LifetimeDays);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = options.Issuer,
            Audience = options.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });

        return new IssuedToken(token, expires);
    }
}
