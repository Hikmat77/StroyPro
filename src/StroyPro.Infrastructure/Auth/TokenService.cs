using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Auth;

public class TokenService(IOptions<JwtOptions> options, TimeProvider time)
{
    public const string StampClaim = "stamp";

    public (string Token, DateTime ExpiresAt) Create(AppUser user, string role)
    {
        var jwt = options.Value;
        var now = time.GetUtcNow().UtcDateTime;
        var expires = now.AddHours(jwt.ExpiresHours);
        var token = new JwtSecurityToken(
            jwt.Issuer,
            jwt.Audience,
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Role, role),
                new Claim(StampClaim, user.SecurityStamp ?? "")
            ],
            now,
            expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
