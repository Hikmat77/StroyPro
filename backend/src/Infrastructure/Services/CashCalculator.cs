using Microsoft.EntityFrameworkCore;
using Application.Rules;
using Infrastructure.Data;

namespace Infrastructure.Services;

/// <summary>Считает наличные по первичным записям. Учитываются только счета с IsCash.</summary>
public class CashCalculator(AppDbContext db)
{
    /// <summary>Один SQL-запрос = один снимок базы, поэтому все слагаемые согласованы между собой.</summary>
    public async Task<CashFlow> GetFlowAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        (await db.Database.SqlQuery<CashFlow>($"""
            SELECT
              COALESCE((SELECT SUM(p.amount) FROM sale_payments p JOIN payment_accounts a ON a.id = p.payment_account_id
                        WHERE a.is_cash AND p.amount > 0 AND p.shop_date BETWEEN {from} AND {to}), 0) AS "Sales",
              COALESCE((SELECT -SUM(p.amount) FROM sale_payments p JOIN payment_accounts a ON a.id = p.payment_account_id
                        WHERE a.is_cash AND p.amount < 0 AND p.shop_date BETWEEN {from} AND {to}), 0) AS "Refunds",
              COALESCE((SELECT -SUM(l.amount) FROM customer_ledger_entries l JOIN payment_accounts a ON a.id = l.payment_account_id
                        WHERE a.is_cash AND l.type = 'Payment' AND l.shop_date BETWEEN {from} AND {to}), 0) AS "DebtPayments",
              COALESCE((SELECT SUM(p.amount) FROM purchase_payments p JOIN payment_accounts a ON a.id = p.payment_account_id
                        WHERE a.is_cash AND p.amount > 0 AND p.shop_date BETWEEN {from} AND {to}), 0) AS "Purchases",
              COALESCE((SELECT -SUM(p.amount) FROM purchase_payments p JOIN payment_accounts a ON a.id = p.payment_account_id
                        WHERE a.is_cash AND p.amount < 0 AND p.shop_date BETWEEN {from} AND {to}), 0) AS "PurchaseRefunds",
              COALESCE((SELECT -SUM(l.amount) FROM supplier_ledger_entries l JOIN payment_accounts a ON a.id = l.payment_account_id
                        WHERE a.is_cash AND l.type = 'Payment' AND l.shop_date BETWEEN {from} AND {to}), 0) AS "SupplierPayments",
              COALESCE((SELECT SUM(e.amount) FROM expenses e JOIN payment_accounts a ON a.id = e.payment_account_id
                        WHERE a.is_cash AND e.shop_date BETWEEN {from} AND {to}), 0) AS "Expenses",
              COALESCE((SELECT SUM(e.amount) FROM expenses e JOIN payment_accounts a ON a.id = e.payment_account_id
                        WHERE a.is_cash AND e.void_shop_date BETWEEN {from} AND {to}), 0) AS "ExpenseRefunds",
              COALESCE((SELECT SUM(m.amount) FROM cash_movements m
                        WHERE m.type = 'In' AND m.shop_date BETWEEN {from} AND {to}), 0) AS "PutIn",
              COALESCE((SELECT SUM(m.amount) FROM cash_movements m
                        WHERE m.type = 'Out' AND m.shop_date BETWEEN {from} AND {to}), 0) AS "TakenOut"
            """).ToListAsync(ct))[0];

    /// <summary>
    /// Утренний остаток = сколько насчитали при предыдущем закрытии. Если какие-то дни между ними не закрыли,
    /// к нему добавляется движение наличных за эти дни.
    /// </summary>
    public async Task<decimal> GetOpeningAsync(DateOnly date, CancellationToken ct)
    {
        var previous = await db.DayCloses.AsNoTracking().Where(d => d.ShopDate < date)
            .OrderByDescending(d => d.ShopDate)
            .Select(d => new { d.ShopDate, d.CountedCash }).FirstOrDefaultAsync(ct);
        var gapStart = previous?.ShopDate.AddDays(1) ?? new DateOnly(2000, 1, 1);
        var gapEnd = date.AddDays(-1);
        var gap = gapStart > gapEnd ? 0 : (await GetFlowAsync(gapStart, gapEnd, ct)).Net;
        return (previous?.CountedCash ?? 0) + gap;
    }
}
