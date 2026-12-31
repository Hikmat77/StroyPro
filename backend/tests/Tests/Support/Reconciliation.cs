using Microsoft.EntityFrameworkCore;
using Infrastructure.Data;

namespace Tests.Support;

/// <summary>Полная сверка базы: каждая проверка возвращает число строк, где цифры не сходятся.</summary>
public static class Reconciliation
{
    private static readonly (string Name, string Sql)[] Checks =
    [
        ("stock = movements", "SELECT p.id FROM products p LEFT JOIN stock_movements m ON m.product_id = p.id GROUP BY p.id HAVING p.quantity <> COALESCE(SUM(m.quantity), 0)"),
        ("sale total = lines - discount", "SELECT s.id FROM sales s JOIN sale_items i ON i.sale_id = s.id GROUP BY s.id HAVING s.total <> SUM(i.line_total) - s.discount"),
        ("line = quantity x price", "SELECT id FROM sale_items WHERE line_total <> ROUND(quantity * unit_price, 2)"),
        ("sale paid = payments", "SELECT s.id FROM sales s LEFT JOIN sale_payments p ON p.sale_id = s.id AND p.amount > 0 GROUP BY s.id HAVING s.paid_total <> COALESCE(SUM(p.amount), 0)"),
        ("voided sale money returned", "SELECT s.id FROM sales s JOIN sale_payments p ON p.sale_id = s.id WHERE s.status = 'Voided' GROUP BY s.id HAVING SUM(p.amount) <> 0"),
        ("sale debt = ledger", "SELECT s.id FROM sales s LEFT JOIN customer_ledger_entries l ON l.sale_id = s.id GROUP BY s.id HAVING COALESCE(SUM(l.amount), 0) <> CASE WHEN s.status = 'Voided' THEN 0 ELSE s.debt_amount END"),
        ("sale stock = lines", "SELECT s.id FROM sales s WHERE (SELECT SUM(quantity) FROM stock_movements WHERE ref_type = 'Sale' AND ref_id = s.id) <> CASE WHEN s.status = 'Voided' THEN 0 ELSE -(SELECT SUM(quantity) FROM sale_items WHERE sale_id = s.id) END"),
        ("purchase total = lines", "SELECT p.id FROM purchases p JOIN purchase_items i ON i.purchase_id = p.id GROUP BY p.id HAVING p.total <> SUM(i.line_total)"),
        ("purchase debt = ledger", "SELECT p.id FROM purchases p LEFT JOIN supplier_ledger_entries l ON l.purchase_id = p.id GROUP BY p.id HAVING COALESCE(SUM(l.amount), 0) <> CASE WHEN p.status = 'Voided' THEN 0 ELSE p.debt_amount END"),
        ("purchase paid = payments", "SELECT p.id FROM purchases p LEFT JOIN purchase_payments x ON x.purchase_id = p.id AND x.amount > 0 GROUP BY p.id HAVING p.paid_total <> COALESCE(SUM(x.amount), 0)"),
        ("voided purchase money returned", "SELECT p.id FROM purchases p JOIN purchase_payments x ON x.purchase_id = p.id WHERE p.status = 'Voided' GROUP BY p.id HAVING SUM(x.amount) <> 0"),
        ("purchase stock = lines", "SELECT p.id FROM purchases p WHERE (SELECT SUM(quantity) FROM stock_movements WHERE ref_type = 'Purchase' AND ref_id = p.id) <> CASE WHEN p.status = 'Voided' THEN 0 ELSE (SELECT SUM(quantity) FROM purchase_items WHERE purchase_id = p.id) END"),
        ("numbers without gaps", "SELECT shop_date FROM sales GROUP BY shop_date HAVING MAX(number) <> COUNT(*) OR MIN(number) <> 1"),
        ("shop date = UTC+5", "SELECT id FROM sales WHERE shop_date <> (created_at AT TIME ZONE 'Asia/Dushanbe')::date"),
        ("opening = previous counted", "SELECT id FROM (SELECT id, shop_date, opening_cash, LAG(counted_cash) OVER w AS counted, LAG(shop_date) OVER w AS previous FROM day_closes WINDOW w AS (ORDER BY shop_date)) d WHERE previous = shop_date - 1 AND opening_cash <> counted")
    ];

    public static async Task<IReadOnlyList<string>> FindProblemsAsync(AppDbContext db)
    {
        var problems = new List<string>();
        foreach (var (name, sql) in Checks)
        {
#pragma warning disable EF1002 // SQL — константы этого файла
            var count = (await db.Database.SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM ({sql}) x").ToListAsync())[0];
#pragma warning restore EF1002
            if (count > 0)
                problems.Add($"{name}: {count}");
        }
        return problems;
    }
}
