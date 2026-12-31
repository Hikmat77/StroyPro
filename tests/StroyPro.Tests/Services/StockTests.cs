using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class StockTests : ShopTest
{
    private async Task<StockAdjustResultDto> Adjust(int product, decimal actual) =>
        (await Call((IStockService s) => s.AdjustAsync(new StockAdjustDto(product, actual, "Ҳисобкунӣ"), default))).Data!;

    [Fact]
    public async Task Counted_quantity_creates_a_movement_for_the_difference()
    {
        var product = await NewProduct(quantity: 100, cost: 60);
        Assert.Equal(-2.5m, (await Adjust(product, 97.5m)).Difference);
        Assert.Equal(0m, (await Adjust(product, 97.5m)).Difference); // повтор ничего не меняет

        var movement = await Query(db => db.StockMovements.SingleAsync(m => m.Type == StockMovementType.Adjustment));
        Assert.Equal((-2.5m, 60m, "Ҳисобкунӣ"), (movement.Quantity, movement.UnitCost, movement.Note));
        Assert.Equal((97.5m, 60m), ((await Product(product)).Quantity, (await Product(product)).AverageCost));
        Assert.Equal(1, await Query(db => db.AuditLogs.CountAsync(a => a.Action == "StockAdjust")));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Verify_finds_a_product_whose_quantity_differs_from_its_movements()
    {
        var good = await NewProduct("А", quantity: 10);
        var bad = await NewProduct("Б", quantity: 10);
        await Sql($"UPDATE products SET quantity = 11 WHERE id = {bad}");
        var result = (await Call((IStockService s) => s.VerifyAsync(default))).Data!;
        Assert.False(result.IsOk);
        Assert.Equal((bad, 11m, 10m), (result.Mismatches.Single().ProductId, result.Mismatches[0].Quantity, result.Mismatches[0].MovementsSum));
        Assert.Equal(2, result.ProductsChecked);
        Assert.NotEqual(good, bad);
    }

    [Fact]
    public async Task Movements_can_be_filtered()
    {
        var product = await NewProduct(quantity: 10);
        await NewProduct("Дигар", quantity: 5);
        await Adjust(product, 8);
        var page = await Call((IStockService s) => s.GetMovementsAsync(
            new StockMovementFilter { ProductId = product, From = new DateOnly(2027, 1, 4), To = new DateOnly(2027, 1, 4) }, default));
        Assert.Equal([StockMovementType.Adjustment, StockMovementType.Opening], page.Data!.Select(m => m.Type));
    }

    [Fact]
    public async Task Operation_is_repeated_on_fresh_data_when_product_changed_meanwhile()
    {
        var product = await NewProduct(quantity: 10);
        var attempts = 0;
        await InScope(async services =>
        {
            var db = services.Get<Infrastructure.Data.AppDbContext>();
            return await services.Get<Infrastructure.Services.TransactionRunner>().RunAsync(async () =>
            {
                attempts++;
                var row = await db.Products.SingleAsync(p => p.Id == product); // нарочно без блокировки
                if (attempts == 1)
                    await Sql($"UPDATE products SET min_stock = 7 WHERE id = {product}");
                row.SalePrice += 1;
                return true;
            }, default);
        });
        Assert.Equal(2, attempts);
        Assert.Equal((101m, 7m), ((await Product(product)).SalePrice, (await Product(product)).MinStock));
    }

    [Fact]
    public async Task Endless_conflict_ends_with_409_after_three_repeats()
    {
        var product = await NewProduct();
        var attempts = 0;
        await Fails(409, () => InScope(services => services.Get<Infrastructure.Services.TransactionRunner>().RunAsync(async () =>
        {
            attempts++;
            var row = await services.Get<Infrastructure.Data.AppDbContext>().Products.SingleAsync(p => p.Id == product);
            await Sql($"UPDATE products SET min_stock = min_stock + 1 WHERE id = {product}");
            row.SalePrice += 1;
            return true;
        }, default)));
        Assert.Equal(4, attempts);
        Assert.Equal(100m, (await Product(product)).SalePrice);
    }
}
