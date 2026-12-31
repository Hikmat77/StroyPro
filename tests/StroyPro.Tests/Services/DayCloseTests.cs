using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class DayCloseTests : SaleTest
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    private async Task<DayCloseDto> Close(decimal counted, DateOnly? date = null) =>
        (await Call((IDayCloseService s) => s.CloseAsync(new CreateDayCloseDto(counted, date), default))).Data!;

    private async Task<DayClosePreviewDto> Preview(DateOnly? date = null) =>
        (await Call((IDayCloseService s) => s.PreviewAsync(date, default))).Data!;

    private async Task<DayCloseDto> Get(DateOnly date) =>
        (await Call((IDayCloseService s) => s.GetAsync(date, default))).Data!;

    private Task<GenericResponse<CashMovementDto>> Move(CashMovementType type, decimal amount, Guid? clientId = null) =>
        Call((ICashMovementService s) => s.CreateAsync(new CreateCashMovementDto(clientId ?? Guid.NewGuid(), type, amount, "Ака"), default));

    private Task Spend(decimal amount, int account = Cash) =>
        Call((IExpenseService s) => s.CreateAsync(new CreateExpenseDto(Guid.NewGuid(), 1, account, amount), default));

    private void NextDay(int days = 1) => Clock.UtcNow = Clock.UtcNow.AddDays(days);

    private async Task SellForCash(decimal amount) =>
        await Sell(Order(await NewProduct("Мол " + Guid.NewGuid(), price: amount, min: 0), 1, amount, Pay(Cash, amount)));

    [Fact]
    public async Task Every_kind_of_cash_operation_is_in_the_formula_and_transfers_are_not()
    {
        var product = await NewProduct(quantity: 100, price: 100, min: 90);
        var supplier = await NewSupplier();
        var customer = await NewCustomer();

        await Move(CashMovementType.In, 1000);                                              // +1000
        await Sell(Order(product, 5, 100, Pay(Cash, 300), Pay(Alif, 200)));                 // +300
        await Sell(Debt(product, 4, 100, customer, 250, null, Pay(Cash, 150)));             // +150
        await Void((await Sell(Order(product, 1, 100, Pay(Cash, 60), Pay(Alif, 40)))).Data!.Id); // +60 −60
        await Call((ICustomerService s) => s.PayAsync(customer, new(Guid.NewGuid(), Cash, 70), default));   // +70
        await Call((ICustomerService s) => s.PayAsync(customer, new(Guid.NewGuid(), Alif, 30), default));
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier,
            [new(product, null, 10, 60)], [Pay(Cash, 200), Pay(Alif, 100)]), default));                     // −200
        await Call((ISupplierLedgerService s) => s.PayAsync(supplier, new(Guid.NewGuid(), Cash, 120), default)); // −120
        await Spend(45.50m);                                                                // −45.50
        await Spend(999, account: Alif);
        await Move(CashMovementType.Out, 400);                                              // −400

        var preview = await Preview();
        Assert.Equal(new CashFlow
        {
            Sales = 510, Refunds = 60, DebtPayments = 70, Purchases = 200, SupplierPayments = 120,
            Expenses = 45.50m, PutIn = 1000, TakenOut = 400
        }, preview.Flow);
        Assert.Equal((0m, 754.50m, false), (preview.OpeningCash, preview.ExpectedCash, preview.IsClosed));

        var close = await Close(750);
        Assert.Equal((Monday, 754.50m, 750m, -4.50m), (close.ShopDate, close.ExpectedCash, close.CountedCash, close.Difference));
        Assert.True((await Preview()).IsClosed);
    }

    [Fact]
    public async Task Next_day_opens_with_the_counted_cash_not_the_expected()
    {
        await SellForCash(500);
        await Close(480); // не хватает 20
        NextDay();
        Assert.Equal((480m, 480m), ((await Preview()).OpeningCash, (await Preview()).ExpectedCash));
        await SellForCash(100);
        var close = await Close(580);
        Assert.Equal((480m, 580m, 0m), (close.OpeningCash, close.ExpectedCash, close.Difference));
    }

    [Fact]
    public async Task Days_that_were_not_closed_are_carried_over()
    {
        await SellForCash(500);
        await Close(500);
        NextDay();
        await SellForCash(70);
        await Move(CashMovementType.Out, 20);
        NextDay(2);
        await SellForCash(30);
        var close = await Close(580);
        Assert.Equal((550m, 580m, 0m), (close.OpeningCash, close.ExpectedCash, close.Difference));
    }

    [Fact]
    public async Task Refund_leaves_the_drawer_on_the_day_of_the_void()
    {
        var product = await NewProduct();
        var sale = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        await Close(100);
        NextDay();
        await Void(sale.Id);
        Assert.Equal(0m, (await Get(Monday)).LateCash); // вчерашняя касса не изменилась
        Assert.Equal((100m, 0m), ((await Preview()).OpeningCash, (await Preview()).ExpectedCash));
    }

    [Fact]
    public async Task Offline_sale_that_arrives_after_closing_is_shown_as_late_cash()
    {
        var product = await NewProduct();
        await SellForCash(500);
        await Close(600); // деньги офлайн-продажи уже лежали в кассе
        NextDay();
        await Sell(Order(product, 1, 100, Pay(Cash, 100)) with { CreatedAt = new DateTimeOffset(2027, 1, 4, 15, 0, 0, TimeSpan.FromHours(5)) });

        var close = await Get(Monday);
        Assert.Equal((500m, 100m, 100m), (close.ExpectedCash, close.Difference, close.LateCash));
        var corrected = (await Call((IDayCloseService s) => s.CorrectAsync(Monday, new CorrectDayCloseDto(600, "Фурӯши офлайн"), default))).Data!;
        Assert.Equal((600m, 0m, 0m), (corrected.ExpectedCash, corrected.Difference, corrected.LateCash));
    }

    [Fact]
    public async Task Correction_moves_the_opening_of_the_next_closed_day()
    {
        await SellForCash(500);
        await Close(400);
        NextDay();
        await SellForCash(50);
        await Close(550);
        Assert.Equal(100m, (await Get(Monday.AddDays(1))).Difference);

        await Call((IDayCloseService s) => s.CorrectAsync(Monday, new CorrectDayCloseDto(500, "Хато ҳисоб шуда буд"), default));
        var next = await Get(Monday.AddDays(1));
        Assert.Equal((500m, 550m, 550m, 0m), (next.OpeningCash, next.ExpectedCash, next.CountedCash, next.Difference));
        Assert.Equal(1, await Query(db => db.AuditLogs.CountAsync(a => a.Action == "Correct")));
        Assert.Equal(1, await Query(db => db.AuditLogs.CountAsync(a => a.Action == "OpeningChanged")));
    }

    [Fact]
    public async Task Day_is_closed_only_once_even_when_pressed_at_the_same_time()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { await Close(0); return 201; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([201, 409, 409, 409], results.Order());
        await Fails(400, () => Close(0, Monday.AddDays(1)));
        await Fails(400, () => Close(-1, Monday.AddDays(-1)));
        await Fails(404, () => Get(Monday.AddDays(-1)));
    }

    [Fact]
    public async Task Repeated_expense_and_cash_movement_are_counted_once()
    {
        var expense = new CreateExpenseDto(Guid.NewGuid(), 1, Cash, 50, "Роҳкиро");
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Call((IExpenseService s) => s.CreateAsync(expense, default))));
        Assert.Single(results, r => r.StatusCode == 201);
        var id = Guid.NewGuid();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Move(CashMovementType.In, 80, id)));
        Assert.Equal(30m, (await Preview()).ExpectedCash);

        await Fails(400, () => Spend(0));
        await Fails(400, () => Spend(1, account: 777));
        await Fails(400, () => Move(CashMovementType.Out, -5));
    }
}
