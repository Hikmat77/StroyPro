using Microsoft.EntityFrameworkCore;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

/// <summary>Одновременные операции на настоящем PostgreSQL.</summary>
public class SaleConcurrencyTests : SaleTest
{
    [Fact]
    public async Task Two_sales_of_one_product_at_the_same_time_are_both_counted()
    {
        var product = await NewProduct(quantity: 10);
        var sales = await Task.WhenAll(
            Sell(Order(product, 3, 100, Pay(Cash, 300))),
            Sell(Order(product, 4, 100, Pay(Cash, 400))));
        Assert.Equal([1, 2], sales.Select(s => s.Data!.Number).Order());
        Assert.Equal(3m, (await Product(product)).Quantity);
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Rush_hour_thirty_parallel_sales()
    {
        var product = await NewProduct(quantity: 100);
        var customer = await NewCustomer();
        var sales = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(_ => Sell(Debt(product, 1.5m, 100, customer, 50, null, Pay(Cash, 100)))));
        Assert.Equal(Enumerable.Range(1, 30), sales.Select(s => s.Data!.Number).Order());
        Assert.Equal((55m, 1500m), ((await Product(product)).Quantity, await Balance(customer)));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Sales_with_products_in_opposite_order_do_not_deadlock()
    {
        var a = await NewProduct("А", quantity: 100);
        var b = await NewProduct("Б", quantity: 100);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Sell(new CreateSaleDto(Guid.NewGuid(),
            i % 2 == 0 ? [new(a, 1, 100), new(b, 1, 100)] : [new(b, 1, 100), new(a, 1, 100)], [Pay(Cash, 200)]))));
        Assert.Equal((80m, 80m), ((await Product(a)).Quantity, (await Product(b)).Quantity));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Sales_purchases_and_voids_mixed_together_keep_stock_exact()
    {
        var product = await NewProduct(quantity: 100, cost: 60);
        var toVoid = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Sell(Order(product, 2, 100, Pay(Cash, 200)))));
        var work = new List<Task>();
        for (var i = 0; i < 5; i++)
        {
            work.Add(Sell(Order(product, 1, 100, Pay(Cash, 100))));
            work.Add(Void(toVoid[i].Data!.Id));
            work.Add(Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), null,
                [new(product, null, 10, 60)], [Pay(Cash, 600)]), default)));
        }
        await Task.WhenAll(work);
        Assert.Equal((145m, 60m), ((await Product(product)).Quantity, (await Product(product)).AverageCost));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Repeat_from_the_offline_queue_returns_the_same_sale()
    {
        var product = await NewProduct(quantity: 10);
        var customer = await NewCustomer();
        var order = Debt(product, 2, 100, customer, 120, null, Pay(Cash, 80));
        var first = await Sell(order);
        var second = await Sell(order);
        Assert.Equal((201, 200), (first.StatusCode, second.StatusCode));
        Assert.Equal(first.Data!.Id, second.Data!.Id);
        Assert.Equal((1, 8m, 120m), (await SalesCount(), (await Product(product)).Quantity, await Balance(customer)));
    }

    [Fact]
    public async Task Double_tap_sends_ten_equal_requests_and_saves_one_sale()
    {
        var product = await NewProduct(quantity: 10);
        var customer = await NewCustomer();
        var order = Debt(product, 2, 100, customer, 120, null, Pay(Cash, 80));
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Sell(order)));
        Assert.Single(results, r => r.StatusCode == 201);
        Assert.Single(results.Select(r => r.Data!.Id).Distinct());
        Assert.Equal((1, 8m, 120m), (await SalesCount(), (await Product(product)).Quantity, await Balance(customer)));
        Assert.Equal(1, await Query(db => db.SalePayments.CountAsync()));
        // Следующая продажа получает номер 2: повторы не съели номера
        Assert.Equal(2, (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!.Number);
    }
}
