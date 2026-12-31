using Microsoft.EntityFrameworkCore;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Reports;

/// <summary>Итоги дней: готовые берём из DailySummary, остальные считаем сразу.</summary>
public class DailySummaryReader(AppDbContext db, ReportQueries queries)
{
    public async Task<IReadOnlyList<DailySummary>> GetAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var days = await db.DailySummaries.AsNoTracking()
            .Where(s => s.ShopDate >= from && s.ShopDate <= to)
            .ToDictionaryAsync(s => s.ShopDate, ct);
        var missing = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays)
            .Where(d => !days.ContainsKey(d)).ToList();
        if (missing.Count > 0)
            foreach (var day in await queries.GetDaysAsync(missing[0], missing[^1], ct))
                days.TryAdd(day.ShopDate, day);
        return days.Values.OrderBy(d => d.ShopDate).ToList();
    }
}
