namespace StroyPro.Domain.Rules;

/// <summary>
/// Единственное место, где считается «день магазина»: UTC+5 (Asia/Dushanbe, без перехода на летнее время).
/// </summary>
public static class ShopClock
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(5);

    public static readonly TimeZoneInfo TimeZone =
        TimeZoneInfo.CreateCustomTimeZone("Shop", Offset, "Asia/Dushanbe", "Asia/Dushanbe");

    private static readonly TimeSpan MaxFuture = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    public static DateOnly ShopDate(DateTime utc) => DateOnly.FromDateTime(utc + Offset);

    /// <summary>Начало дня магазина в UTC. Конец дня = начало следующего.</summary>
    public static DateTime DayStartUtc(DateOnly shopDate) =>
        DateTime.SpecifyKind(shopDate.ToDateTime(TimeOnly.MinValue) - Offset, DateTimeKind.Utc);

    /// <summary>
    /// Время с устройства принимаем, если оно не в будущем (+5 минут) и не старше 7 дней; иначе время сервера.
    /// </summary>
    public static DateTime ResolveCreatedAt(DateTimeOffset? deviceTime, DateTime utcNow)
    {
        if (deviceTime is not { } device)
            return utcNow;
        var utc = device.UtcDateTime;
        return utc > utcNow + MaxFuture || utc < utcNow - MaxAge ? utcNow : utc;
    }
}
