using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StroyPro.Application.Interfaces;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Auth;

public class UserSessionValidator(AppDbContext db, IMemoryCache cache) : IUserSessionValidator
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    private record Session(string? Stamp, string? Role);

    public async Task<bool> IsValidAsync(int userId, string? role, string? securityStamp, CancellationToken ct)
    {
        var session = await cache.GetOrCreateAsync(Key(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Lifetime;
            return await (
                from user in db.Users
                where user.Id == userId && user.IsActive
                join userRole in db.UserRoles on user.Id equals userRole.UserId
                join r in db.Roles on userRole.RoleId equals r.Id
                select new Session(user.SecurityStamp, r.Name)).FirstOrDefaultAsync(ct);
        });
        return session is not null && session.Stamp == securityStamp && session.Role == role;
    }

    public void Forget(int userId) => cache.Remove(Key(userId));

    private static string Key(int userId) => $"session:{userId}";
}
