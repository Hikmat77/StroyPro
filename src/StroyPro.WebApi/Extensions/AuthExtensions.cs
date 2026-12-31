using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using StroyPro.Application.Interfaces;
using StroyPro.Infrastructure.Auth;

namespace StroyPro.WebApi.Extensions;

public static class AuthExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
        jwt.Validate();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddAuthorization();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwt.Issuer,
                ValidAudience = jwt.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromMinutes(1)
            };
            o.Events = new JwtBearerEvents { OnTokenValidated = CheckSessionAsync };
        });
        return services;
    }

    /// <summary>Отключённый сотрудник или старый пароль: токен перестаёт действовать сразу.</summary>
    private static async Task CheckSessionAsync(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        var sessions = context.HttpContext.RequestServices.GetRequiredService<IUserSessionValidator>();
        var valid = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await sessions.IsValidAsync(userId, principal.FindFirstValue(ClaimTypes.Role),
                principal.FindFirstValue(TokenService.StampClaim), context.HttpContext.RequestAborted);
        if (!valid)
            context.Fail("Session is no longer valid");
    }
}

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public int? IdOrNull => int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public string? Role => User?.FindFirstValue(ClaimTypes.Role);
}
