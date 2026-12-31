using Microsoft.EntityFrameworkCore;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;
using Tests.Support;

namespace Tests.Services;

public class ExpenseVoidTests : SaleTest
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    private async Task<int> Spend(decimal amount, int account = Cash) =>
        (await Call((IExpenseService s) => s.CreateAsync(new CreateExpenseDto(Guid.NewGuid(), 1, account, amount), default))).Data!.Id;

    private Task<GenericResponse<ExpenseDto>> VoidExpense(int id) =>
        Call((IExpenseService s) => s.VoidAsync(id, new VoidDocumentDto("Хато"), default));

    private async Task<DayClosePreviewDto> Drawer() =>
        (await Call((IDayCloseService s) => s.PreviewAsync(null, default))).Data!;

    private async Task<PeriodReportDto> Report(DateOnly from, DateOnly to) =>
        (await Call((IReportService s) => s.GetPeriodAsync(from, to, default))).Data!;

    [Fact]
    public async Task Voided_expense_leaves_reports_and_money_returns_today()
    {
        var wrong = await Spend(500);
        await Spend(30);
        await Call((IDayCloseService s) => s.CloseAsync(new CreateDayCloseDto(0), default));
        await Call((IMaintenanceService s) => s.BuildDailySummariesAsync(default)); // готовые итоги должны сброситься

        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        User.Become(Roles.Manager);
        var result = (await VoidExpense(wrong)).Data!;
        User.Become(Roles.Admin);

        Assert.Equal((DocumentStatus.Voided, "Хато", "Manager", 500m), (result.Status, result.VoidReason, result.VoidedByName, result.Amount));
        Assert.Equal((500m, 500m), ((await Drawer()).Flow.ExpenseRefunds, (await Drawer()).ExpectedCash));
        Assert.Equal(0m, (await Call((IDayCloseService s) => s.GetAsync(Monday, default))).Data!.LateCash);
        var report = await Report(Monday, Monday.AddDays(1));
        Assert.Equal((30m, 30m, -30m), (report.Expenses, report.ExpensesByCategory.Single().Amount, report.NetProfit));
        Assert.Equal(30m, (await Call((IReportService s) => s.GetDashboardAsync(default))).Data!.Yesterday.Expenses);
        Assert.Equal(2, await Query(db => db.Expenses.CountAsync()));
        Assert.Equal(1, await Query(db => db.AuditLogs.CountAsync(a => a.EntityType == "Expense" && a.Action == "Void")));
    }

    [Fact]
    public async Task Same_day_void_gives_zero_and_other_accounts_do_not_touch_the_drawer()
    {
        await VoidExpense(await Spend(70));
        await VoidExpense(await Spend(40, Alif));
        await VoidExpense(await Spend(20, OwnerMoney));
        var drawer = await Drawer();
        Assert.Equal((70m, 70m, 0m), (drawer.Flow.Expenses, drawer.Flow.ExpenseRefunds, drawer.ExpectedCash));
        Assert.Equal(0m, (await Report(Monday, Monday)).Expenses);
    }

    [Fact]
    public async Task Pressed_four_times_at_once_is_voided_once()
    {
        var id = await Spend(70);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { return (await VoidExpense(id)).StatusCode; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([200, 409, 409, 409], results.Order());
        Assert.Equal(0m, (await Drawer()).ExpectedCash);
        await Fails(404, () => VoidExpense(999));
        var voided = (await Call((IExpenseService s) => s.GetListAsync(new ExpenseFilter { Status = DocumentStatus.Voided }, default))).Data!;
        Assert.Equal([id], voided.Select(e => e.Id));
    }
}
