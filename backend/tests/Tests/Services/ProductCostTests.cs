using Microsoft.EntityFrameworkCore;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;
using Tests.Support;

namespace Tests.Services;

public class ProductCostTests : SaleTest
{
    private async Task<ProductsReportDto> Report(int take = 20) =>
        (await Call((IReportService s) => s.GetProductsAsync(null, null, TopBy.Amount, 30, take, default))).Data!;

    private async Task<ProductDto> SetCost(int id, decimal cost) =>
        (await Call((IProductService s) => s.SetCostAsync(id, new SetCostDto(cost, "Аз дафтар"), default))).Data!;

    [Fact]
    public async Task Products_without_cost_are_listed_only_for_admin()
    {
        await NewProduct("Семент", quantity: 10, cost: 60);
        await NewProduct("Холӣ", quantity: 0, cost: 0);
        var cheap = await NewProduct("Мех", price: 10, min: 0, quantity: 5, cost: 0);
        var expensive = await NewProduct("Дрел", price: 300, min: 0, quantity: 2, cost: 0);
        var negative = await NewProduct("Минус", quantity: 0, cost: 0);
        await Sell(Order(negative, 1, 100, Pay(Cash, 100)));

        var report = await Report();
        Assert.Equal([(expensive, 2m, 300m), (cheap, 5m, 10m), (negative, -1m, 100m)],
            report.WithoutCost!.Select(p => (p.ProductId, p.Quantity, p.SalePrice)));
        var one = await Report(take: 1);
        Assert.Equal((1, 3), (one.WithoutCost!.Count, one.WithoutCostCount));

        User.Become(Roles.Manager);
        Assert.Equal((null, null), ((await Report()).WithoutCost, (await Report()).WithoutCostCount));
    }

    [Fact]
    public async Task Admin_sets_the_cost_and_only_new_sales_use_it()
    {
        var product = await NewProduct(quantity: 10, cost: 0);
        var before = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        Assert.Equal(60.1234m, (await SetCost(product, 60.1234m)).AverageCost);
        await SetCost(product, 60.1234m); // повтор ничего не меняет
        var after = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;

        Assert.Equal((0m, 60.1234m), (before.Items.Single().CostPrice, after.Items.Single().CostPrice));
        Assert.Equal(139.88m, (await Call((IReportService s) => s.GetPeriodAsync(null, null, default))).Data!.GrossProfit); // 100 + (100 − 60.12)
        Assert.Empty((await Report()).WithoutCost!);
        Assert.Equal(8m, (await Product(product)).Quantity);
        await AssertStockIsConsistent();

        var log = await Query(db => db.AuditLogs.SingleAsync(a => a.Action == "CostChange"));
        Assert.Contains("60.1234", log.NewValues);
        var movement = await Query(db => db.StockMovements.SingleAsync(m => m.Type == StockMovementType.CostChange));
        Assert.Equal((0m, 60.1234m, "Аз дафтар"), (movement.Quantity, movement.UnitCost, movement.Note));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.23456)]
    public async Task Wrong_cost_is_rejected(decimal cost)
    {
        var product = await NewProduct(cost: 60);
        await Fails(400, () => SetCost(product, cost));
        Assert.Equal(60m, (await Product(product)).AverageCost);
        await Fails(404, () => SetCost(9999, 10));
    }
}
