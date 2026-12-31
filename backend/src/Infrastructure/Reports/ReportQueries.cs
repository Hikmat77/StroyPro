using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Application.DTOs;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Data;

namespace Infrastructure.Reports;

/// <summary>
/// Тяжёлые отчёты на Dapper: только чтение, только с параметрами. Отменённые продажи, приходы и расходы
/// не входят в отчёты; деньги считаются по дню, когда они реально пришли или вернулись.
/// </summary>
public class ReportQueries(AppDbContext db)
{
    static ReportQueries()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.AddTypeHandler(new DateOnlyHandler());
    }

    private sealed class DateOnlyHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.DbType = DbType.Date;
            parameter.Value = value;
        }

        public override DateOnly Parse(object value) =>
            value is DateOnly date ? date : DateOnly.FromDateTime((DateTime)value);
    }

    private async Task<List<T>> QueryAsync<T>(string sql, object parameters, CancellationToken ct) =>
        (await db.Database.GetDbConnection().QueryAsync<T>(new CommandDefinition(sql, parameters,
            db.Database.CurrentTransaction?.GetDbTransaction(), cancellationToken: ct))).AsList();

    /// <summary>Итоги каждого дня периода из первичных записей.</summary>
    public Task<List<DailySummary>> GetDaysAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<DailySummary>("""
            WITH days AS (SELECT d::date AS shop_date FROM generate_series(@from::date, @to::date, interval '1 day') d),
            s AS (SELECT shop_date, COUNT(*) AS sales_count, SUM(total) AS revenue, SUM(debt_amount) AS new_debts, SUM(discount) AS discount
                  FROM sales WHERE status = 'Completed' AND shop_date BETWEEN @from AND @to GROUP BY shop_date),
            i AS (SELECT s.shop_date, SUM(i.line_total - ROUND(i.cost_price * i.quantity, 2)) AS margin
                  FROM sale_items i JOIN sales s ON s.id = i.sale_id
                  WHERE s.status = 'Completed' AND s.shop_date BETWEEN @from AND @to GROUP BY s.shop_date),
            m AS (SELECT x.shop_date, SUM(x.amount) FILTER (WHERE a.is_cash) AS cash, SUM(x.amount) FILTER (WHERE NOT a.is_cash) AS transfer,
                         SUM(x.amount) FILTER (WHERE x.is_debt) AS debt_payments
                  FROM (SELECT shop_date, payment_account_id, amount, FALSE AS is_debt FROM sale_payments WHERE shop_date BETWEEN @from AND @to
                        UNION ALL
                        SELECT shop_date, payment_account_id, -amount, TRUE FROM customer_ledger_entries
                        WHERE type = 'Payment' AND shop_date BETWEEN @from AND @to) x
                  JOIN payment_accounts a ON a.id = x.payment_account_id GROUP BY x.shop_date),
            e AS (SELECT shop_date, SUM(amount) AS expenses FROM expenses WHERE status = 'Completed' AND shop_date BETWEEN @from AND @to GROUP BY shop_date)
            SELECT days.shop_date, COALESCE(s.sales_count, 0)::int AS sales_count, COALESCE(s.revenue, 0) AS revenue,
                   COALESCE(i.margin, 0) - COALESCE(s.discount, 0) AS gross_profit, COALESCE(e.expenses, 0) AS expenses,
                   COALESCE(m.cash, 0) AS cash_received, COALESCE(m.transfer, 0) AS transfer_received,
                   COALESCE(s.new_debts, 0) AS new_debts, COALESCE(m.debt_payments, 0) AS debt_payments
            FROM days LEFT JOIN s USING (shop_date) LEFT JOIN i USING (shop_date) LEFT JOIN m USING (shop_date) LEFT JOIN e USING (shop_date)
            ORDER BY days.shop_date
            """, new { from, to }, ct);

    public Task<List<AccountReceiptDto>> GetReceiptsAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<AccountReceiptDto>("""
            SELECT * FROM (SELECT a.id AS payment_account_id, a.name AS payment_account_name, a.is_cash, a.outgoing_only, a.sort_order,
                   COALESCE((SELECT SUM(p.amount) FROM sale_payments p WHERE p.payment_account_id = a.id AND p.amount > 0 AND p.shop_date BETWEEN @from AND @to), 0) AS from_sales,
                   COALESCE((SELECT -SUM(p.amount) FROM sale_payments p WHERE p.payment_account_id = a.id AND p.amount < 0 AND p.shop_date BETWEEN @from AND @to), 0) AS refunds,
                   COALESCE((SELECT -SUM(l.amount) FROM customer_ledger_entries l WHERE l.payment_account_id = a.id AND l.type = 'Payment' AND l.shop_date BETWEEN @from AND @to), 0) AS from_debts
            FROM payment_accounts a) r
            WHERE NOT outgoing_only OR from_sales <> 0 OR refunds <> 0 OR from_debts <> 0
            ORDER BY sort_order, payment_account_id
            """, new { from, to }, ct);

    public Task<List<NamedAmountDto>> GetExpensesByCategoryAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<NamedAmountDto>("""
            SELECT c.id, c.name, SUM(e.amount) AS amount
            FROM expenses e JOIN expense_categories c ON c.id = e.expense_category_id
            WHERE e.status = 'Completed' AND e.shop_date BETWEEN @from AND @to GROUP BY c.id, c.name ORDER BY amount DESC, c.id
            """, new { from, to }, ct);

    public sealed record PeriodExtras
    {
        public decimal DiscountTotal { get; init; }
        public int VoidedCount { get; init; }
        public decimal PurchasesTotal { get; init; }
        public decimal SupplierPayments { get; init; }
    }

    public async Task<PeriodExtras> GetPeriodExtrasAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        (await QueryAsync<PeriodExtras>("""
            SELECT COALESCE((SELECT SUM(discount) FROM sales WHERE status = 'Completed' AND shop_date BETWEEN @from AND @to), 0) AS discount_total,
                   (SELECT COUNT(*) FROM sales WHERE status = 'Voided' AND shop_date BETWEEN @from AND @to)::int AS voided_count,
                   COALESCE((SELECT SUM(total) FROM purchases WHERE status = 'Completed' AND shop_date BETWEEN @from AND @to), 0) AS purchases_total,
                   COALESCE((SELECT -SUM(amount) FROM supplier_ledger_entries WHERE type = 'Payment' AND shop_date BETWEEN @from AND @to), 0) AS supplier_payments
            """, new { from, to }, ct))[0];

    public sealed record ShopState
    {
        public decimal CustomerDebtTotal { get; init; }
        public decimal SupplierDebtTotal { get; init; }
        public int LowStockCount { get; init; }
        public int NegativeStockCount { get; init; }
        public int OpenRequestsCount { get; init; }
    }

    /// <summary>Аванс одного клиента не уменьшает долг другого, поэтому складываем только положительные балансы.</summary>
    public async Task<ShopState> GetStateAsync(CancellationToken ct) =>
        (await QueryAsync<ShopState>("""
            SELECT COALESCE((SELECT SUM(b) FROM (SELECT SUM(amount) AS b FROM customer_ledger_entries GROUP BY customer_id) x WHERE b > 0), 0) AS customer_debt_total,
                   COALESCE((SELECT SUM(b) FROM (SELECT SUM(amount) AS b FROM supplier_ledger_entries GROUP BY supplier_id) x WHERE b > 0), 0) AS supplier_debt_total,
                   (SELECT COUNT(*) FROM products WHERE is_active AND quantity <= min_stock)::int AS low_stock_count,
                   (SELECT COUNT(*) FROM products WHERE quantity < 0)::int AS negative_stock_count,
                   (SELECT COUNT(*) FROM product_requests WHERE status = 'Open')::int AS open_requests_count
            """, new { }, ct))[0];

    public Task<List<TopProductDto>> GetTopProductsAsync(DateOnly from, DateOnly to, TopBy by, int take, CancellationToken ct) =>
        QueryAsync<TopProductDto>($"""
            SELECT p.id AS product_id, p.code, p.name, p.unit, SUM(i.quantity) AS quantity, SUM(i.line_total) AS amount,
                   SUM(i.line_total - ROUND(i.cost_price * i.quantity, 2)) AS profit
            FROM sale_items i JOIN sales s ON s.id = i.sale_id JOIN products p ON p.id = i.product_id
            WHERE s.status = 'Completed' AND s.shop_date BETWEEN @from AND @to
            GROUP BY p.id ORDER BY {by switch { TopBy.Quantity => "quantity", TopBy.Profit => "profit", _ => "amount" }} DESC, p.id LIMIT @take
            """, new { from, to, take }, ct);

    /// <summary>Лежит на складе, но с даты since не продавался (и появился раньше неё).</summary>
    public Task<List<SlowProductDto>> GetSlowProductsAsync(DateOnly since, int take, CancellationToken ct) =>
        QueryAsync<SlowProductDto>("""
            SELECT p.id AS product_id, p.code, p.name, p.unit, p.quantity, ROUND(p.quantity * p.average_cost, 2) AS stock_value, l.last_sale_date
            FROM products p
            LEFT JOIN (SELECT i.product_id, MAX(s.shop_date) AS last_sale_date FROM sale_items i JOIN sales s ON s.id = i.sale_id
                       WHERE s.status = 'Completed' GROUP BY i.product_id) l ON l.product_id = p.id
            WHERE p.is_active AND p.quantity > 0 AND p.created_at < @sinceUtc AND (l.last_sale_date IS NULL OR l.last_sale_date < @since)
            ORDER BY stock_value DESC, p.id LIMIT @take
            """, new { since, sinceUtc = ShopClock.DayStartUtc(since), take }, ct);

    public Task<List<StockAlertDto>> GetStockAlertsAsync(bool negativeOnly, int take, CancellationToken ct) =>
        QueryAsync<StockAlertDto>("""
            SELECT id AS product_id, code, name, unit, quantity, min_stock FROM products
            WHERE CASE WHEN @negativeOnly THEN quantity < 0 ELSE is_active AND quantity <= min_stock END
            ORDER BY quantity - min_stock, id LIMIT @take
            """, new { negativeOnly, take }, ct);

    /// <summary>Минус на складе тоже считаем: такой товар уже продавали без себестоимости.</summary>
    public async Task<(List<NoCostProductDto> Items, int Count)> GetWithoutCostAsync(int take, CancellationToken ct) =>
        (await QueryAsync<NoCostProductDto>("""
            SELECT id AS product_id, code, name, unit, quantity, sale_price FROM products
            WHERE average_cost = 0 AND quantity <> 0 ORDER BY quantity * sale_price DESC, id LIMIT @take
            """, new { take }, ct),
        (await QueryAsync<int>("SELECT COUNT(*)::int FROM products WHERE average_cost = 0 AND quantity <> 0", new { }, ct))[0]);

    public Task<List<AskedProductDto>> GetMostAskedAsync(int take, CancellationToken ct) =>
        QueryAsync<AskedProductDto>("""
            SELECT id, text, ask_count, last_asked_at FROM product_requests
            WHERE status IN ('Open', 'InShoppingList') ORDER BY ask_count DESC, last_asked_at DESC, id LIMIT @take
            """, new { take }, ct);

    public Task<List<SellerReportDto>> GetSellersAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<SellerReportDto>("""
            SELECT u.id AS seller_id, u.full_name AS seller_name,
                   COUNT(*) FILTER (WHERE s.status = 'Completed')::int AS sales_count,
                   COALESCE(SUM(s.total) FILTER (WHERE s.status = 'Completed'), 0) AS total,
                   COALESCE(SUM(s.discount) FILTER (WHERE s.status = 'Completed'), 0) AS discount,
                   COALESCE(SUM(s.debt_amount) FILTER (WHERE s.status = 'Completed'), 0) AS debts,
                   COUNT(*) FILTER (WHERE s.status = 'Voided')::int AS voided_count,
                   COALESCE(SUM(m.margin - s.discount) FILTER (WHERE s.status = 'Completed'), 0) AS profit
            FROM sales s JOIN users u ON u.id = s.seller_id
            JOIN LATERAL (SELECT SUM(i.line_total - ROUND(i.cost_price * i.quantity, 2)) AS margin FROM sale_items i WHERE i.sale_id = s.id) m ON TRUE
            WHERE s.shop_date BETWEEN @from AND @to
            GROUP BY u.id, u.full_name ORDER BY total DESC, u.id
            """, new { from, to }, ct);

    public Task<List<HourPointDto>> GetHoursAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<HourPointDto>("""
            SELECT h.hour, COUNT(s.id)::int AS sales_count, COALESCE(SUM(s.total), 0) AS revenue
            FROM generate_series(0, 23) AS h(hour)
            LEFT JOIN sales s ON s.status = 'Completed' AND s.shop_date BETWEEN @from AND @to
                 AND EXTRACT(HOUR FROM (s.created_at AT TIME ZONE 'UTC') + @offset) = h.hour
            GROUP BY h.hour ORDER BY h.hour
            """, new { from, to, offset = ShopClock.Offset }, ct);

    public Task<List<CategoryPointDto>> GetCategoriesAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        QueryAsync<CategoryPointDto>("""
            SELECT c.id AS category_id, c.name AS category_name, SUM(i.line_total) AS revenue,
                   SUM(i.line_total - ROUND(i.cost_price * i.quantity, 2)) AS profit
            FROM sale_items i JOIN sales s ON s.id = i.sale_id JOIN products p ON p.id = i.product_id JOIN categories c ON c.id = p.category_id
            WHERE s.status = 'Completed' AND s.shop_date BETWEEN @from AND @to
            GROUP BY c.id, c.name ORDER BY revenue DESC, c.id
            """, new { from, to }, ct);
}
