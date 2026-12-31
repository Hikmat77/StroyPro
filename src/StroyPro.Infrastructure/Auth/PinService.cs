using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Common;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Auth;

public class PinService(
    AppDbContext db,
    IPasswordHasher<AppUser> hasher,
    IMemoryCache cache,
    ICurrentUser currentUser,
    ILogger<PinService> logger) : IPinService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan BlockTime = TimeSpan.FromMinutes(10);

    private sealed class Attempts
    {
        public int Count;
    }

    public static bool IsValidFormat(string pin) => pin.Length is >= 4 and <= 6 && pin.All(char.IsAsciiDigit);

    public async Task<int> VerifyApproverAsync(string pin, CancellationToken ct)
    {
        // PIN короткий, поэтому подбор ограничен: 5 ошибок → пауза 10 минут для этого продавца
        var attempts = cache.GetOrCreate($"pin-attempts:{currentUser.Id}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = BlockTime;
            return new Attempts();
        })!;
        if (Volatile.Read(ref attempts.Count) >= MaxAttempts)
            throw new BusinessException("PIN 5 маротиба нодуруст ворид шуд. Баъд аз 10 дақиқа кӯшиш кунед");

        if (await FindOwnerAsync(pin, ct) is { } approver)
        {
            Interlocked.Exchange(ref attempts.Count, 0);
            return approver.Id;
        }

        Interlocked.Increment(ref attempts.Count);
        logger.LogWarning("Wrong approver PIN entered by user {UserId}", currentUser.Id);
        throw new BusinessException("PIN-и мудир нодуруст аст");
    }

    public async Task<AppUser?> FindOwnerAsync(string pin, CancellationToken ct)
    {
        var approvers = await (
            from user in db.Users.AsNoTracking()
            where user.IsActive && user.PinHash != null
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join role in db.Roles on userRole.RoleId equals role.Id
            where role.Name == Roles.Admin || role.Name == Roles.Manager
            select user).ToListAsync(ct);
        return approvers.FirstOrDefault(u =>
            hasher.VerifyHashedPassword(u, u.PinHash!, pin) != PasswordVerificationResult.Failed);
    }
}
