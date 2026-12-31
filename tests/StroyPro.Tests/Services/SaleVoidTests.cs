using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class SaleVoidTests : SaleTest
{
    [Fact]
    public async Task Void_returns_goods_money_and_debt()
    {
        var product = await NewProduct(quantity: 10);
        var customer = await NewCustomer();
        var sale = (await Sell(Debt(product, 3, 100, customer, 150, null, Pay(Cash, 100), Pay(Alif, 50)))).Data!;
        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        User.Become(Roles.Manager);

        var voided = (await Void(sale.Id, "Муштарӣ баргардонд")).Data!;
        Assert.Equal((SaleStatus.Voided, "Муштарӣ баргардонд", "Manager", (DateTime?)Clock.UtcNow),
            (voided.Status, voided.VoidReason, voided.VoidedByName, voided.VoidedAt));

        Assert.Equal((10m, 60m), ((await Product(product)).Quantity, (await Product(product)).AverageCost));
        Assert.Equal(0m, await Balance(customer));
        // Деньги возвращаются из кассы дня отмены, а не дня продажи
        var refunds = await Query(db => db.SalePayments.Where(p => p.Amount < 0).OrderBy(p => p.PaymentAccountId).ToListAsync());
        Assert.Equal([(Cash, -100m), (Alif, -50m)], refunds.Select(p => (p.PaymentAccountId, p.Amount)));
        Assert.All(refunds, r => Assert.Equal(new DateOnly(2027, 1, 5), r.ShopDate));
        Assert.Equal((300m, 150m, 150m), (voided.Total, voided.PaidTotal, voided.DebtAmount)); // сама продажа не переписана
        Assert.Equal(1, await Query(db => db.AuditLogs.CountAsync(a => a.Action == "Void" && a.UserId == TestUsers.ManagerId)));
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Second_void_is_409_and_changes_nothing()
    {
        var product = await NewProduct(quantity: 10);
        var sale = (await Sell(Order(product, 3, 100, Pay(Cash, 300)))).Data!;
        await Void(sale.Id);
        await Fails(409, () => Void(sale.Id));
        await Fails(404, () => Void(999));
        Assert.Equal(10m, (await Product(product)).Quantity);
    }

    [Fact]
    public async Task Void_pressed_five_times_at_once_works_once()
    {
        var product = await NewProduct(quantity: 10);
        var customer = await NewCustomer();
        var sale = (await Sell(Debt(product, 3, 100, customer, 300))).Data!;
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            try { return (await Void(sale.Id)).StatusCode; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([200, 409, 409, 409, 409], results.Order());
        Assert.Equal((10m, 0m), ((await Product(product)).Quantity, await Balance(customer)));
        await AssertStockIsConsistent();
    }
}
