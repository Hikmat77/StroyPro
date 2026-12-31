using Microsoft.EntityFrameworkCore;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Rules;
using Domain.Enums;
using Domain.Rules;
using Tests.Support;

namespace Tests.Services;

public class PurchaseVoidTests : SaleTest
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    private async Task<PurchaseDto> Buy(int product, decimal quantity, decimal cost, int? supplier = null, params PaymentInputDto[] payments) =>
        (await Call((IPurchaseService s) => s.CreateAsync(
            new CreatePurchaseDto(Guid.NewGuid(), supplier, [new(product, null, quantity, cost)], payments), default))).Data!;

    private Task<PurchaseDto> BuyForCash(int product, decimal quantity, decimal cost) =>
        Buy(product, quantity, cost, null, Pay(Cash, quantity * cost));

    private Task<GenericResponse<PurchaseDto>> VoidPurchase(int id) =>
        Call((IPurchaseService s) => s.VoidAsync(id, new VoidDocumentDto(" Хато навишта шуд "), default));

    private async Task<decimal> SupplierBalance(int supplier) =>
        (await Call((ISupplierService s) => s.GetAsync(supplier, default))).Data!.Balance;

    private async Task<DayClosePreviewDto> Drawer(DateOnly? day = null) =>
        (await Call((IDayCloseService s) => s.PreviewAsync(day, default))).Data!;

    private async Task<PeriodReportDto> Report(DateOnly day) =>
        (await Call((IReportService s) => s.GetPeriodAsync(day, day, default))).Data!;

    private async Task<(decimal Quantity, decimal Cost)> Stock(int product)
    {
        var p = await Product(product);
        return (p.Quantity, p.AverageCost);
    }

    private async Task AssertEverythingReconciles() =>
        Assert.Empty(await Query(Reconciliation.FindProblemsAsync));

    [Fact]
    public async Task Everything_returns_and_money_comes_back_today_to_where_it_was_paid_from()
    {
        var product = await NewProduct(quantity: 100, cost: 60);
        var supplier = await NewSupplier();
        var purchase = await Buy(product, 50, 66, supplier, Pay(Cash, 1000), Pay(Alif, 300), Pay(OwnerMoney, 200));
        Assert.Equal((150m, 62m), await Stock(product));
        await Call((IDayCloseService s) => s.CloseAsync(new CreateDayCloseDto(0), default));

        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        var result = await VoidPurchase(purchase.Id);

        Assert.Equal((100m, 60m), await Stock(product));
        Assert.Equal(0m, await SupplierBalance(supplier));
        Assert.Equal((DocumentStatus.Voided, "Хато навишта шуд", "Admin"), (result.Data!.Status, result.Data.VoidReason, result.Data.VoidedByName));
        Assert.Empty(result.Data.Warnings);
        Assert.Contains("1 000", result.Message);

        // Только 1000 из кассы вернулись в кассу, и только сегодня; закрытый понедельник не изменился
        Assert.Equal((0m, 1000m, 1000m), ((await Drawer()).Flow.Purchases, (await Drawer()).Flow.PurchaseRefunds, (await Drawer()).ExpectedCash));
        Assert.Equal(1000m, (await Drawer(Monday)).Flow.Purchases);
        Assert.Equal(0m, (await Call((IDayCloseService s) => s.GetAsync(Monday, default))).Data!.LateCash);
        Assert.Equal((0m, 0m), ((await Report(Monday)).PurchasesTotal, (await Report(Monday.AddDays(1))).PurchasesTotal));
        await AssertEverythingReconciles();

        var log = await Query(db => db.AuditLogs.SingleAsync(a => a.EntityType == "Purchase" && a.Action == "Void"));
        Assert.Contains("Хато навишта шуд", log.NewValues);
        Assert.Contains("62", log.NewValues); // старая и новая себестоимость
        Assert.Equal(1, await Query(db => db.PurchaseItems.CountAsync())); // ничего не удалено
    }

    [Fact]
    public async Task Second_void_and_unknown_purchase_are_rejected()
    {
        var product = await NewProduct(quantity: 0);
        var purchase = await BuyForCash(product, 5, 10);
        await VoidPurchase(purchase.Id);
        await Fails(409, () => VoidPurchase(purchase.Id));
        await Fails(404, () => VoidPurchase(999));
        Assert.Equal((0m, 0m), ((await Stock(product)).Quantity, (await Drawer()).ExpectedCash));
    }

    [Fact]
    public async Task Pressed_four_times_at_once_is_voided_once()
    {
        var product = await NewProduct(quantity: 10);
        var purchase = await BuyForCash(product, 5, 10);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { return (await VoidPurchase(purchase.Id)).StatusCode; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([200, 409, 409, 409], results.Order());
        Assert.Equal((10m, 60m), await Stock(product));
        await AssertEverythingReconciles();
    }

    /// <summary>Обе отмены гарантированно стоят внутри операции одновременно: пока товар занят, ни одна не закончится.</summary>
    [Fact]
    public async Task Second_void_waits_for_the_first_even_when_both_are_already_inside()
    {
        var product = await NewProduct(quantity: 10);
        var purchase = await BuyForCash(product, 5, 10);
        var voids = await Query(async db =>
        {
            await using var hold = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlAsync($"SELECT id FROM products WHERE id = {product} FOR UPDATE");
            var started = Enumerable.Range(0, 2).Select(async _ =>
            {
                try { return (await VoidPurchase(purchase.Id)).StatusCode; }
                catch (BusinessException e) { return e.StatusCode; }
            }).ToArray();
            for (var i = 0; await WaitingAsync(db) < 2; i++)
            {
                Assert.True(i < 500, "Both voids should be waiting for a lock");
                await Task.Delay(20);
            }
            await hold.RollbackAsync();
            return started;
        });

        Assert.Equal([200, 409], (await Task.WhenAll(voids)).Order());
        Assert.Equal((10m, 60m), await Stock(product));
        await AssertEverythingReconciles();

        static Task<int> WaitingAsync(Infrastructure.Data.AppDbContext db) => db.Database.SqlQuery<int>($"""
            SELECT COUNT(*)::int AS "Value" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'
            """).SingleAsync();
    }

    [Fact]
    public async Task Debt_that_was_already_paid_becomes_our_advance_and_covers_the_next_purchase()
    {
        var product = await NewProduct(quantity: 0);
        var supplier = await NewSupplier();
        var purchase = await Buy(product, 10, 100, supplier, Pay(Cash, 300));
        await Call((ISupplierLedgerService s) => s.PayAsync(supplier, new(Guid.NewGuid(), Cash, 500), default));
        Assert.Equal(200m, await SupplierBalance(supplier));

        var result = (await VoidPurchase(purchase.Id)).Data!;
        Assert.Equal(-500m, await SupplierBalance(supplier));
        Assert.Contains("500", result.Warnings.Single());
        // 500 остались у поставщика: в кассу вернулись только 300, оплаченные в самом приходе
        Assert.Equal(-500m, (await Drawer()).ExpectedCash);
        Assert.Equal(0m, (await Call((IReportService s) => s.GetDashboardAsync(default))).Data!.SupplierDebtTotal);

        await Buy(product, 10, 80, supplier);
        Assert.Equal(300m, await SupplierBalance(supplier));
        await AssertEverythingReconciles();
    }

    [Fact]
    public async Task Goods_already_sold_go_negative_with_a_warning_and_old_profit_stays()
    {
        var product = await NewProduct(quantity: 0, cost: 0, price: 100, min: 0);
        var wrong = await BuyForCash(product, 10, 60);
        await Sell(Order(product, 8, 100, Pay(Cash, 800)));

        var result = (await VoidPurchase(wrong.Id)).Data!;
        Assert.Contains("-8", result.Warnings.Single());
        Assert.Equal((-8m, 60m), await Stock(product)); // другой цены нет: последняя известная лучше нуля
        Assert.Equal(320m, (await Report(Monday)).GrossProfit);

        await BuyForCash(product, 10, 70);
        Assert.Equal((2m, 70m), await Stock(product));
        await AssertEverythingReconciles();
    }

    [Fact]
    public async Task Average_cost_is_as_if_the_purchase_never_happened()
    {
        // Вычитание суммы дало бы (11·55 − 600) / 1 = 5 сомони вместо 50
        var product = await NewProduct(quantity: 10, cost: 50);
        var wrong = await BuyForCash(product, 10, 60);
        await Sell(Order(product, 9, 100, Pay(Cash, 900)));
        await VoidPurchase(wrong.Id);
        Assert.Equal((1m, 50m), await Stock(product));

        // Ошибка в нуле: 6000 вместо 60. Вычитание после продаж дало бы отрицательную цену
        var other = await NewProduct("Гаҷ", quantity: 10, cost: 50, price: 10_000);
        var huge = await BuyForCash(other, 10, 6000);
        await Sell(Order(other, 15, 10_000, Pay(Cash, 150_000)));
        await VoidPurchase(huge.Id);
        Assert.Equal((-5m, 50m), await Stock(other));
    }

    [Fact]
    public async Task Later_purchases_and_the_owners_own_cost_are_kept()
    {
        var product = await NewProduct(quantity: 10, cost: 50);
        var first = await BuyForCash(product, 10, 90);
        await BuyForCash(product, 10, 60);
        await VoidPurchase(first.Id);
        Assert.Equal((20m, 55m), await Stock(product));

        var second = await BuyForCash(product, 20, 99);
        await Call((IProductService s) => s.SetCostAsync(product, new SetCostDto(52.5m), default));
        await VoidPurchase(second.Id);
        Assert.Equal((20m, 52.5m), await Stock(product));
    }

    [Fact]
    public async Task Cost_known_without_stock_survives_a_voided_purchase()
    {
        var product = await NewProduct(quantity: 0, cost: 50);
        await VoidPurchase((await BuyForCash(product, 1, 600)).Id);
        Assert.Equal((0m, 50m), await Stock(product));
    }

    [Fact]
    public async Task One_product_in_two_lines_is_returned_whole()
    {
        var product = await NewProduct(quantity: 10, cost: 50);
        var purchase = (await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(product, null, 10, 60), new(product, null, 20, 70)], [Pay(Cash, 2000)]), default))).Data!;
        await VoidPurchase(purchase.Id);
        Assert.Equal((10m, 50m), await Stock(product));
        await AssertEverythingReconciles();
    }

    [Fact]
    public async Task List_shows_the_status()
    {
        var product = await NewProduct();
        var voided = await BuyForCash(product, 1, 10);
        await BuyForCash(product, 1, 20);
        await VoidPurchase(voided.Id);
        var list = (await Call((IPurchaseService s) => s.GetListAsync(new PurchaseFilter { Status = DocumentStatus.Voided }, default))).Data!;
        Assert.Equal([(voided.Id, DocumentStatus.Voided)], list.Select(p => (p.Id, p.Status)));
    }

    /// <summary>Случайная жизнь магазина, где всё идёт одновременно: цифры обязаны сойтись при любом порядке.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Random_parallel_purchases_sales_and_voids_always_reconcile(int seed)
    {
        var random = new Random(seed);
        var supplier = await NewSupplier();
        var products = new List<int>();
        for (var i = 0; i < 3; i++)
            products.Add(await NewProduct($"Мол {i}", quantity: 20, cost: 50 + i, price: 1000, min: 0));

        for (var round = 0; round < 6; round++)
        {
            var open = await Query(db => db.Purchases.Where(p => p.Status == DocumentStatus.Completed).Select(p => p.Id).ToListAsync());
            var work = new List<Task>();
            for (var i = 0; i < 4; i++)
            {
                var (a, b) = (products[random.Next(3)], products[random.Next(3)]);
                var (quantity, cost) = (random.Next(1, 30), random.Next(1, 9000) / 100m);
                work.Add(Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier,
                    [new(a, null, quantity, cost), new(b, null, 3, 7.77m)], [Pay(Cash, 1)]), default)));
                work.Add(Sell(Order(b, random.Next(1, 25), 0)));
            }
            work.AddRange(open.Where(_ => random.Next(2) == 0).Select(id => VoidPurchase(id)));
            await Task.WhenAll(work);
        }

        await AssertEverythingReconciles();
        foreach (var id in products)
        {
            var product = await Product(id);
            var history = await Query(db => db.StockMovements.Where(m => m.ProductId == id &&
                    !(m.RefType == StockRefType.Purchase && db.Purchases.Any(p => p.Id == m.RefId && p.Status == DocumentStatus.Voided)))
                .OrderBy(m => m.Id).Select(m => new CostMovement(m.Type, m.Quantity, m.UnitCost)).ToListAsync());
            Assert.Equal(AverageCost.Replay(history), product.AverageCost);
            Assert.True(product.AverageCost > 0);
        }
    }
}
