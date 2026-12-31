using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Services;

namespace Infrastructure.Reports;

public class ReportService(
    ReportQueries queries,
    DailySummaryReader days,
    CashCalculator cash,
    ICurrentUser currentUser,
    TimeProvider time) : IReportService
{
    private const int MaxDays = 400;

    private DateOnly Today => ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);

    /// <summary>Прибыль видит только владелец.</summary>
    private decimal? Profit(decimal? value) => currentUser.IsAdmin ? value : null;

    public async Task<GenericResponse<DashboardDto>> GetDashboardAsync(CancellationToken ct)
    {
        var week = (await days.GetAsync(Today.AddDays(-6), Today, ct)).Select(ToDto).ToList();
        var state = await queries.GetStateAsync(ct);
        var opening = await cash.GetOpeningAsync(Today, ct);
        var flow = await cash.GetFlowAsync(Today, Today, ct);
        return GenericResponse<DashboardDto>.Ok(new DashboardDto
        {
            Today = week[^1],
            Yesterday = week[^2],
            AverageCheckToday = Average(week[^1].Revenue, week[^1].SalesCount),
            CashInDrawer = flow.Expected(opening),
            CustomerDebtTotal = state.CustomerDebtTotal,
            SupplierDebtTotal = state.SupplierDebtTotal,
            LowStockCount = state.LowStockCount,
            NegativeStockCount = state.NegativeStockCount,
            OpenRequestsCount = state.OpenRequestsCount,
            Last7Days = week
        });
    }

    public async Task<GenericResponse<PeriodReportDto>> GetPeriodAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = Range(from, to, defaultDays: 1);
        var totals = await queries.GetDaysAsync(start, end, ct);
        var extras = await queries.GetPeriodExtrasAsync(start, end, ct);
        var revenue = totals.Sum(d => d.Revenue);
        var count = totals.Sum(d => d.SalesCount);
        var gross = totals.Sum(d => d.GrossProfit);
        var expenses = totals.Sum(d => d.Expenses);
        return GenericResponse<PeriodReportDto>.Ok(new PeriodReportDto
        {
            From = start,
            To = end,
            SalesCount = count,
            AverageCheck = Average(revenue, count),
            Revenue = revenue,
            DiscountTotal = extras.DiscountTotal,
            VoidedCount = extras.VoidedCount,
            NewDebts = totals.Sum(d => d.NewDebts),
            DebtPayments = totals.Sum(d => d.DebtPayments),
            Expenses = expenses,
            PurchasesTotal = extras.PurchasesTotal,
            SupplierPayments = extras.SupplierPayments,
            GrossProfit = Profit(gross),
            NetProfit = Profit(gross - expenses),
            Received = await queries.GetReceiptsAsync(start, end, ct),
            ExpensesByCategory = await queries.GetExpensesByCategoryAsync(start, end, ct)
        });
    }

    public async Task<GenericResponse<ProductsReportDto>> GetProductsAsync(DateOnly? from, DateOnly? to, TopBy topBy,
        int slowDays, int take, CancellationToken ct)
    {
        if (slowDays is < 1 or > MaxDays || take is < 1 or > 200)
            throw new BusinessException("slowDays бояд аз 1 то 400 ва take аз 1 то 200 бошад");
        // Порядок «по прибыли» тоже раскрыл бы прибыль
        if (topBy == TopBy.Profit && !currentUser.IsAdmin)
            throw BusinessException.Forbidden("Фоидаро танҳо соҳиби мағоза мебинад");

        var (start, end) = Range(from, to, defaultDays: 30);
        var top = await queries.GetTopProductsAsync(start, end, topBy, take, ct);
        var withoutCost = currentUser.IsAdmin ? await queries.GetWithoutCostAsync(take, ct) : ((List<NoCostProductDto>, int)?)null;
        return GenericResponse<ProductsReportDto>.Ok(new ProductsReportDto
        {
            Top = top.ConvertAll(p => p with { Profit = Profit(p.Profit) }),
            Slow = await queries.GetSlowProductsAsync(Today.AddDays(-slowDays), take, ct),
            Low = await queries.GetStockAlertsAsync(negativeOnly: false, take, ct),
            Negative = await queries.GetStockAlertsAsync(negativeOnly: true, take, ct),
            MostAsked = await queries.GetMostAskedAsync(take, ct),
            WithoutCost = withoutCost?.Item1,
            WithoutCostCount = withoutCost?.Item2
        });
    }

    public async Task<GenericResponse<IReadOnlyList<SellerReportDto>>> GetSellersAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = Range(from, to, defaultDays: 1);
        var sellers = await queries.GetSellersAsync(start, end, ct);
        return GenericResponse<IReadOnlyList<SellerReportDto>>.Ok(sellers.ConvertAll(s => s with { Profit = Profit(s.Profit) }));
    }

    public async Task<GenericResponse<ChartsDto>> GetChartsAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = Range(from, to, defaultDays: 30);
        var categories = await queries.GetCategoriesAsync(start, end, ct);
        return GenericResponse<ChartsDto>.Ok(new ChartsDto
        {
            ByDay = (await days.GetAsync(start, end, ct)).Select(ToDto).ToList(),
            ByHour = await queries.GetHoursAsync(start, end, ct),
            ByCategory = categories.ConvertAll(c => c with { Profit = Profit(c.Profit) })
        });
    }

    private (DateOnly From, DateOnly To) Range(DateOnly? from, DateOnly? to, int defaultDays)
    {
        var end = to ?? Today;
        var start = from ?? end.AddDays(1 - defaultDays);
        if (start > end)
            throw new BusinessException("Санаи аввал бояд пеш аз санаи охир бошад");
        if (end.DayNumber - start.DayNumber >= MaxDays)
            throw new BusinessException($"Давра аз {MaxDays} рӯз зиёд буда наметавонад");
        return (start, end);
    }

    private static decimal Average(decimal revenue, int count) => count == 0 ? 0 : Money.Round(revenue / count);

    private DayTotalsDto ToDto(DailySummary day) => new()
    {
        ShopDate = day.ShopDate,
        SalesCount = day.SalesCount,
        Revenue = day.Revenue,
        GrossProfit = Profit(day.GrossProfit),
        Expenses = day.Expenses,
        NetProfit = Profit(day.GrossProfit - day.Expenses),
        CashReceived = day.CashReceived,
        TransferReceived = day.TransferReceived,
        NewDebts = day.NewDebts,
        DebtPayments = day.DebtPayments
    };
}
