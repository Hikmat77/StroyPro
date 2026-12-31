using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class PurchaseTests : ShopTest
{
    private static CreatePurchaseDto Order(int productId, decimal quantity, decimal cost, int? supplierId = null,
        params PaymentInputDto[] payments) =>
        new(Guid.NewGuid(), supplierId, [new PurchaseItemInputDto(productId, null, quantity, cost)], payments);

    private Task<GenericResponse<PurchaseDto>> Create(CreatePurchaseDto dto) =>
        Call((IPurchaseService s) => s.CreateAsync(dto, default));

    private static NewProductDto NewItem(string name) => new(null, name, 1, Unit.Piece, 50, 45);

    [Fact]
    public async Task Purchase_updates_stock_average_cost_payments_and_supplier_debt()
    {
        var product = await NewProduct(quantity: 100, cost: 60);
        var supplier = await NewSupplier();
        var result = (await Create(Order(product, 50, 66, supplier,
            new PaymentInputDto(Cash, 1000), new PaymentInputDto(Alif, 500)))).Data!;

        Assert.Equal((3300m, 1500m, 1800m), (result.Total, result.PaidTotal, result.DebtAmount));
        Assert.Equal(["Нақд", "Alif"], result.Payments.Select(p => p.PaymentAccountName));
        Assert.Equal("Семент", result.Items.Single().ProductName);
        var after = await Product(product);
        Assert.Equal((150m, 62m), (after.Quantity, after.AverageCost));
        var debt = await Query(db => db.SupplierLedger.SingleAsync());
        Assert.Equal((supplier, 1800m, (int?)result.Id), (debt.SupplierId, debt.Amount, debt.PurchaseId));
        Assert.Equal(1800m, (await Call((ISupplierService s) => s.GetAsync(supplier, default))).Data!.Balance);
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Same_product_in_two_lines_is_averaged_step_by_step()
    {
        var product = await NewProduct(quantity: 10, cost: 50);
        await Create(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(product, null, 10, 60), new(product, null, 20, 70)], [new(Cash, 2000)]));
        var after = await Product(product);
        Assert.Equal((40m, 62.5m), (after.Quantity, after.AverageCost)); // (10·50+10·60)/20=55; (20·55+20·70)/40=62.5
    }

    [Fact]
    public async Task Negative_stock_takes_the_new_price()
    {
        var product = await NewProduct(quantity: 0, cost: 60);
        await Sql($"UPDATE products SET quantity = -5 WHERE id = {product}");
        await Create(Order(product, 10, 80, null, new PaymentInputDto(Cash, 800)));
        var after = await Product(product);
        Assert.Equal((5m, 80m), (after.Quantity, after.AverageCost));
    }

    [Fact]
    public async Task New_product_can_be_created_inside_a_purchase()
    {
        var result = (await Create(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(null, NewItem("Краскаи ҷигарӣ"), 12, 30.5m)], [new(Cash, 366)]))).Data!;
        var product = await Product(result.Items.Single().ProductId);
        Assert.Equal(("Краскаи ҷигарӣ", 12m, 30.5m, 50m), (product.Name, product.Quantity, product.AverageCost, product.SalePrice));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Error_in_the_middle_leaves_nothing_behind()
    {
        var product = await NewProduct(quantity: 10);
        // Первая строка уже создала товар, вторая ссылается на несуществующий
        await Fails(404, () => Create(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(null, NewItem("Моли нав"), 1, 10), new(product, null, 1, 10), new(99999, null, 1, 10)], [new(Cash, 30)])));
        await Fails(400, () => Create(Order(product, 1, 10, null, new PaymentInputDto(777, 10))));

        Assert.Equal(1, await Query(db => db.Products.CountAsync()));
        Assert.Equal(0, await Query(db => db.Purchases.CountAsync()));
        Assert.Equal(10m, (await Product(product)).Quantity);
    }

    [Fact]
    public async Task Wrong_money_is_rejected()
    {
        var product = await NewProduct();
        await Fails(400, () => Create(Order(product, 1, 100, null, new PaymentInputDto(Cash, 101)))); // переплата
        await Fails(400, () => Create(Order(product, 1, 100, null, new PaymentInputDto(Cash, 50)))); // долг без поставщика
        await Fails(400, () => Create(Order(product, 1, 100, null, new PaymentInputDto(Cash, 0), new PaymentInputDto(Alif, 100))));
        await Fails(400, () => Create(Order(product, 0, 100)));
        await Fails(400, () => Create(Order(product, 1, 100.001m)));
        await Fails(400, () => Create(new CreatePurchaseDto(Guid.NewGuid(), null, [])));
        await Fails(400, () => Create(Order(product, 1, 1, null, new PaymentInputDto(Cash, 1)) with { ClientId = Guid.Empty }));
    }

    [Fact]
    public async Task Repeat_with_same_client_id_returns_the_same_purchase()
    {
        var product = await NewProduct(quantity: 0);
        var order = Order(product, 5, 10, null, new PaymentInputDto(Cash, 50));
        var first = await Create(order);
        var second = await Create(order);
        Assert.Equal((201, 200), (first.StatusCode, second.StatusCode));
        Assert.Equal(first.Data!.Id, second.Data!.Id);
        Assert.Equal(5m, (await Product(product)).Quantity);
    }

    [Fact]
    public async Task Same_purchase_sent_five_times_at_once_is_saved_once()
    {
        var product = await NewProduct(quantity: 0);
        var order = Order(product, 5, 10, await NewSupplier());
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Create(order)));
        Assert.Single(results.Select(r => r.Data!.Id).Distinct());
        Assert.Single(results, r => r.StatusCode == 201);
        Assert.Equal(5m, (await Product(product)).Quantity);
        Assert.Equal(50m, await Query(db => db.SupplierLedger.SumAsync(e => e.Amount)));
    }

    [Fact]
    public async Task Ten_parallel_purchases_of_one_product_are_all_counted()
    {
        var product = await NewProduct(quantity: 10, cost: 50);
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Create(Order(product, 1, 50, null, new PaymentInputDto(Cash, 50)))));
        var after = await Product(product);
        Assert.Equal((20m, 50m), (after.Quantity, after.AverageCost));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task List_is_filtered_by_shop_date()
    {
        var product = await NewProduct();
        await Create(Order(product, 1, 10, null, new PaymentInputDto(Cash, 10)));
        var today = new DateOnly(2027, 1, 4);
        async Task<int> Count(DateOnly from, DateOnly to) => (await Call((IPurchaseService s) =>
            s.GetListAsync(new PurchaseFilter { From = from, To = to }, default))).TotalRecords;
        Assert.Equal(1, await Count(today, today));
        Assert.Equal(0, await Count(today.AddDays(1), today.AddDays(2)));
    }
}
