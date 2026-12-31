using Microsoft.EntityFrameworkCore;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class ReportTests : SaleTest
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    private async Task<PeriodReportDto> Period(DateOnly? from = null, DateOnly? to = null) =>
        (await Call((IReportService s) => s.GetPeriodAsync(from, to, default))).Data!;

    private async Task<DashboardDto> Dashboard() => (await Call((IReportService s) => s.GetDashboardAsync(default))).Data!;

    private async Task<ChartsDto> Charts() => (await Call((IReportService s) => s.GetChartsAsync(null, null, default))).Data!;

    private Task<int> BuildSummaries() => Call((IMaintenanceService s) => s.BuildDailySummariesAsync(default));

    /// <summary>День с известными цифрами: всё посчитано вручную.</summary>
    private async Task<(int Cement, int Nails, int Customer)> KnownDay()
    {
        var cement = await NewProduct("Семент", price: 100, min: 80, quantity: 50, cost: 60);
        var nails = await NewProduct("Мех", price: 20, min: 10, quantity: 10, cost: 12.35m, unit: Unit.Kg);
        var customer = await NewCustomer();
        // 3×95 + 2.5×18 − 5 = 325; себестоимость 180 + 30.875→30.88; прибыль 325 − 210.88 = 114.12
        await Sell(new CreateSaleDto(Guid.NewGuid(), [new(cement, 3, 95), new(nails, 2.5m, 18)],
            [Pay(Cash, 100), Pay(Alif, 80)], 5, customer, new SaleDebtInputDto(145)));
        User.Become(Roles.Seller);
        await Sell(Order(cement, 1, 100, Pay(Cash, 100))); // прибыль 40
        var wrong = (await Sell(Order(cement, 10, 100, Pay(Cash, 1000)))).Data!;
        User.Become(Roles.Admin);
        await Void(wrong.Id);
        await Call((ICustomerService s) => s.PayAsync(customer, new(Guid.NewGuid(), Alif, 45), default));
        await Call((IExpenseService s) => s.CreateAsync(new CreateExpenseDto(Guid.NewGuid(), 1, Cash, 30), default));
        return (cement, nails, customer);
    }

    [Fact]
    public async Task Period_matches_numbers_counted_by_hand()
    {
        await KnownDay();
        var report = await Period();
        Assert.Equal((2, 425m, 212.50m, 5m, 1), (report.SalesCount, report.Revenue, report.AverageCheck, report.DiscountTotal, report.VoidedCount));
        Assert.Equal((145m, 45m, 30m), (report.NewDebts, report.DebtPayments, report.Expenses));
        Assert.Equal((154.12m, 124.12m), (report.GrossProfit, report.NetProfit));
        Assert.Equal([("Нақд", 1200m, 1000m, 0m, 200m), ("Alif", 80m, 0m, 45m, 125m), ("DC", 0m, 0m, 0m, 0m), ("Дигар", 0m, 0m, 0m, 0m)],
            report.Received.Select(r => (r.PaymentAccountName, r.FromSales, r.Refunds, r.FromDebts, r.Total)));
        Assert.Equal([("Роҳкиро", 30m)], report.ExpensesByCategory.Select(e => (e.Name, e.Amount)));
        // Выручка = полученные деньги + новые долги − оплаты старых долгов
        Assert.Equal(report.Revenue, report.Received.Sum(r => r.Total) - report.DebtPayments + report.NewDebts);
    }

    [Fact]
    public async Task Manager_gets_reports_without_profit()
    {
        await KnownDay();
        User.Become(Roles.Manager);
        var report = await Period();
        Assert.Equal((425m, null, null), (report.Revenue, report.GrossProfit, report.NetProfit));
        var dashboard = await Dashboard();
        Assert.All(dashboard.Last7Days.Append(dashboard.Today), d => Assert.Equal((null, null), (d.GrossProfit, d.NetProfit)));
        Assert.All((await Call((IReportService s) => s.GetSellersAsync(null, null, default))).Data!, s => Assert.Null(s.Profit));
        Assert.All((await Charts()).ByCategory, c => Assert.Null(c.Profit));
        var products = (await Call((IReportService s) => s.GetProductsAsync(null, null, TopBy.Amount, 30, 20, default))).Data!;
        Assert.All(products.Top, p => Assert.Null(p.Profit));
        await Fails(403, () => Call((IReportService s) => s.GetProductsAsync(null, null, TopBy.Profit, 30, 20, default)));
    }

    [Fact]
    public async Task Dashboard_shows_today_yesterday_cash_and_debts()
    {
        await KnownDay();
        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        var dashboard = await Dashboard();
        Assert.Equal((Monday.AddDays(1), 0m), (dashboard.Today.ShopDate, dashboard.Today.Revenue));
        Assert.Equal((425m, 154.12m, 200m, 125m), (dashboard.Yesterday.Revenue, dashboard.Yesterday.GrossProfit,
            dashboard.Yesterday.CashReceived, dashboard.Yesterday.TransferReceived));
        Assert.Equal((170m, 100m, 0m), (dashboard.CashInDrawer, dashboard.CustomerDebtTotal, dashboard.SupplierDebtTotal));
        Assert.Equal(7, dashboard.Last7Days.Count);
    }

    [Fact]
    public async Task Ready_summary_is_dropped_when_something_changes_in_that_day()
    {
        var (cement, _, _) = await KnownDay();
        Assert.Equal(60, await BuildSummaries());
        Assert.Equal(0, await BuildSummaries());
        await Sql("UPDATE daily_summaries SET revenue = 111 WHERE shop_date = '2027-01-04'");
        Assert.Equal(111m, (await Dashboard()).Today.Revenue); // действительно читает готовые итоги

        var sale = (await Sell(Order(cement, 1, 100, Pay(Cash, 100)))).Data!; // после ночной задачи
        Assert.Equal(525m, (await Dashboard()).Today.Revenue);

        Clock.UtcNow = Clock.UtcNow.AddDays(3);
        await BuildSummaries();
        await Void(sale.Id); // отмена меняет и старый день
        var week = (await Dashboard()).Last7Days;
        Assert.Equal((425m, 300m), (week.Single(d => d.ShopDate == Monday).Revenue, week.Single(d => d.ShopDate == Monday).CashReceived));
        Assert.Equal(-100m, week[^1].CashReceived);
    }

    [Fact]
    public async Task Summaries_built_during_sales_are_never_stale()
    {
        var product = await NewProduct(quantity: 1000);
        var work = Enumerable.Range(0, 15).Select(_ => (Task)Sell(Order(product, 1, 100, Pay(Cash, 100)))).ToList();
        work.AddRange(Enumerable.Range(0, 3).Select(_ => BuildSummaries()));
        await Task.WhenAll(work);
        Assert.Equal((15, 1500m), ((await Dashboard()).Today.SalesCount, (await Dashboard()).Today.Revenue));
    }

    [Fact]
    public async Task Sellers_report_counts_each_person_separately()
    {
        await KnownDay();
        var sellers = (await Call((IReportService s) => s.GetSellersAsync(null, null, default))).Data!;
        Assert.Equal([("Admin", 1, 325m, 145m, 0, 114.12m), ("Seller", 1, 100m, 0m, 1, 40m)],
            sellers.Select(s => (s.SellerName, s.SalesCount, s.Total, s.Debts, s.VoidedCount, s.Profit!.Value)));
    }

    [Fact]
    public async Task Charts_by_day_hour_and_category()
    {
        await KnownDay();
        Clock.UtcNow = new DateTime(2027, 1, 4, 19, 30, 0, DateTimeKind.Utc); // 00:30 следующего дня
        await Sell(Order(await NewProduct("Лак", price: 40, min: 0), 1, 40, Pay(Cash, 40)));

        var charts = await Charts();
        Assert.Equal(30, charts.ByDay.Count);
        Assert.Equal([425m, 40m], charts.ByDay.TakeLast(2).Select(d => d.Revenue));
        Assert.Equal(24, charts.ByHour.Count);
        Assert.Equal([(0, 1, 40m), (12, 2, 425m)], charts.ByHour.Where(h => h.SalesCount > 0).Select(h => (h.Hour, h.SalesCount, h.Revenue)));
        Assert.Equal(470m, charts.ByCategory.Single().Revenue); // без скидки 5 на всю продажу
    }

    [Fact]
    public async Task Products_report_lists_top_slow_low_and_negative()
    {
        var (cement, nails, _) = await KnownDay();
        await NewProduct("Мурда", quantity: 7, cost: 10);
        await NewProduct("Кам", quantity: 1, minStock: 5);
        var negative = await NewProduct("Минус", quantity: 0);
        Clock.UtcNow = Clock.UtcNow.AddDays(20);
        await Sell(Order(negative, 2, 100, Pay(Cash, 200)));
        await Sell(Order(cement, 1, 100, Pay(Cash, 100)));
        await Call((IProductRequestService s) => s.CreateAsync(new("гилем"), default));
        Clock.UtcNow = Clock.UtcNow.AddDays(15);

        var report = (await Call((IReportService s) => s.GetProductsAsync(Monday, Monday, TopBy.Quantity, 30, 20, default))).Data!;
        Assert.Equal([(cement, 4m, 385m, 145m), (nails, 2.5m, 45m, 14.12m)],
            report.Top.Select(p => (p.ProductId, p.Quantity, p.Amount, p.Profit!.Value)));
        Assert.Equal(["Мех", "Мурда", "Кам"], report.Slow.Select(p => p.Name)); // цемент продавали 15 дней назад
        Assert.Equal((92.63m, (DateOnly?)Monday), (report.Slow[0].StockValue, report.Slow[0].LastSaleDate));
        Assert.Equal(["Кам", "Минус"], report.Low.Select(p => p.Name));
        Assert.Equal([("Минус", -2m)], report.Negative.Select(p => (p.Name, p.Quantity)));
        Assert.Equal(["гилем"], report.MostAsked.Select(r => r.Text));
        await Fails(400, () => Period(Monday, Monday.AddDays(-1)));
    }
}
