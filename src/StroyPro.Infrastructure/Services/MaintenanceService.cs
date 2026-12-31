using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;
using StroyPro.Infrastructure.Reports;

namespace StroyPro.Infrastructure.Services;

public class MaintenanceService(
    AppDbContext db,
    TransactionRunner transactions,
    MoneyGuard guard,
    ReportQueries queries,
    TimeProvider time) : IMaintenanceService
{
    private const int SummaryDays = 60;
    private const int MaxLines = 30;

    private DateOnly Today => ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);

    public async Task<int> BuildDailySummariesAsync(CancellationToken ct)
    {
        var from = Today.AddDays(1 - SummaryDays);
        var ready = (await db.DailySummaries.Where(s => s.ShopDate >= from).Select(s => s.ShopDate).ToListAsync(ct)).ToHashSet();
        var missing = Enumerable.Range(0, SummaryDays).Select(from.AddDays).Where(d => !ready.Contains(d)).ToList();
        foreach (var day in missing)
            await transactions.RunAsync(async () =>
            {
                // Ждём незаконченные продажи этого дня; новые подождут нас и потом сбросят эти итоги
                await guard.LockDayExclusiveAsync(day, ct);
                if (await db.DailySummaries.AnyAsync(s => s.ShopDate == day, ct))
                    return true;
                var summary = (await queries.GetDaysAsync(day, day, ct))[0];
                summary.ComputedAt = time.GetUtcNow().UtcDateTime;
                db.DailySummaries.Add(summary);
                return true;
            }, ct);
        return missing.Count;
    }

    public async Task<int> NotifyLowStockAsync(CancellationToken ct)
    {
        var products = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && p.Quantity <= p.MinStock)
            .OrderBy(p => p.Quantity - p.MinStock).ThenBy(p => p.Id)
            .Select(p => new { p.Name, p.Quantity }).ToListAsync(ct);
        return await NotifyAsync(NotificationKind.LowStock, $"{products.Count} мол тамом шуда истодааст",
            products.Select(p => $"{p.Name} — монд {p.Quantity:0.###}").ToList(), ct);
    }

    public async Task<int> NotifyDueDebtsAsync(CancellationToken ct)
    {
        var today = Today;
        var customers = await db.Customers.AsNoTracking().Where(c => c.Ledger.Sum(e => e.Amount) > 0)
            .Select(c => new
            {
                c.FullName,
                Entries = c.Ledger.Select(e => new DebtEntry(e.Amount, e.SaleId, e.Type == CustomerLedgerType.DebtVoid, e.DueDate, e.CreatedAt)).ToList()
            }).ToListAsync(ct);
        var overdue = customers.Select(c => (c.FullName, State: DebtAging.Calculate(c.Entries, today)))
            .Where(c => c.State.Overdue > 0).OrderBy(c => c.State.OverdueSince).ToList();
        var created = await NotifyAsync(NotificationKind.CustomerDebtDue, $"Мӯҳлати қарзи {overdue.Count} муштарӣ гузашт",
            overdue.Select(c => $"{c.FullName} — {Money.Format(c.State.Overdue)} сомонӣ (аз {c.State.OverdueSince:dd.MM.yyyy})").ToList(), ct);

        // О своём долге поставщику напоминаем в сам день срока, а не после него
        var suppliers = await db.Suppliers.AsNoTracking().Where(s => s.Ledger.Sum(e => e.Amount) > 0)
            .Select(s => new
            {
                s.Name,
                Entries = s.Ledger.Select(e => new DebtEntry(e.Amount, e.PurchaseId, false, e.DueDate, e.CreatedAt)).ToList()
            }).ToListAsync(ct);
        var due = suppliers.Select(s => (s.Name, State: DebtAging.Calculate(s.Entries, today.AddDays(1))))
            .Where(s => s.State.Overdue > 0).OrderBy(s => s.State.OverdueSince).ToList();
        return created + await NotifyAsync(NotificationKind.SupplierDebtDue, $"Вақти додани қарзи мо: {due.Count} таъминкунанда",
            due.Select(s => $"{s.Name} — {Money.Format(s.State.Overdue)} сомонӣ (мӯҳлат {s.State.OverdueSince:dd.MM.yyyy})").ToList(), ct);
    }

    /// <summary>Одно уведомление в день для каждой роли, даже если задача запустилась дважды.</summary>
    private async Task<int> NotifyAsync(NotificationKind kind, string title, List<string> lines, CancellationToken ct)
    {
        if (lines.Count == 0)
            return 0;
        var today = Today;
        var body = string.Join('\n', lines.Take(MaxLines));
        if (lines.Count > MaxLines)
            body += $"\n… ва боз {lines.Count - MaxLines}";
        if (body.Length > 4000)
            body = body[..4000];

        var created = 0;
        foreach (var role in new[] { Roles.Admin, Roles.Manager })
        {
            if (await db.Notifications.AnyAsync(n => n.Kind == kind && n.ShopDate == today && n.ForRole == role, ct))
                continue;
            db.Notifications.Add(new Notification
            {
                Kind = kind,
                ShopDate = today,
                Title = title,
                Body = body,
                ForRole = role,
                CreatedAt = time.GetUtcNow().UtcDateTime
            });
            created++;
        }
        await db.SaveChangesAsync(ct);
        return created;
    }
}
