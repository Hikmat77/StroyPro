using Microsoft.EntityFrameworkCore;
using Npgsql;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class SaleTests : SaleTest
{
    [Fact]
    public async Task Mixed_payment_with_debt_is_written_everywhere()
    {
        var cement = await NewProduct("Семент", price: 100, min: 90, quantity: 50, cost: 60);
        var nails = await NewProduct("Мех", price: 20, min: 15, quantity: 10, cost: 12.35m, unit: Unit.Kg);
        var customer = await NewCustomer();
        User.Become(Roles.Seller);

        var response = await Sell(new CreateSaleDto(Guid.NewGuid(),
            [new(cement, 3, 95), new(nails, 2.5m, 18)], [Pay(Cash, 100), Pay(Alif, 80)],
            Discount: 5, CustomerId: customer, Debt: new SaleDebtInputDto(145, new DateOnly(2027, 2, 1))));

        Assert.Equal(201, response.StatusCode);
        var sale = response.Data!;
        Assert.Equal((350m, 5m, 325m, 180m, 145m), (sale.Subtotal, sale.Discount, sale.Total, sale.PaidTotal, sale.DebtAmount));
        Assert.Equal((1, new DateOnly(2027, 1, 4), "Саид", "Seller"), (sale.Number, sale.ShopDate, sale.CustomerName, sale.SellerName));
        Assert.Equal([("Нақд", 100m), ("Alif", 80m)], sale.Payments.Select(p => (p.PaymentAccountName, p.Amount)));
        Assert.Empty(sale.Warnings);

        Assert.Equal(47m, (await Product(cement)).Quantity);
        Assert.Equal(7.5m, (await Product(nails)).Quantity);
        Assert.Equal(145m, await Balance(customer));
        var item = await Query(db => db.SaleItems.SingleAsync(i => i.ProductId == nails));
        Assert.Equal((20m, 18m, 12.35m, 45m, "Мех", Unit.Kg), (item.ListPrice, item.UnitPrice, item.CostPrice, item.LineTotal, item.ProductName, item.Unit));
        await AsAdmin(async () => { await AssertStockIsConsistent(); return true; });
    }

    [Fact]
    public async Task Cost_and_list_price_stay_as_they_were_on_the_day_of_sale()
    {
        var product = await NewProduct(price: 100, cost: 60, quantity: 10);
        var sale = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(product, null, 9, 80)], [Pay(Cash, 720)]), default));
        await Sql("UPDATE products SET sale_price = 200, name = 'Номи нав'");

        var item = (await Call((ISaleService s) => s.GetAsync(sale.Id, default))).Data!.Items.Single();
        Assert.Equal((60m, 100m, "Семент"), (item.CostPrice, item.ListPrice, item.ProductName));
        Assert.Equal(70m, (await Product(product)).AverageCost);
    }

    [Fact]
    public async Task Price_below_minimum_needs_the_manager()
    {
        var product = await NewProduct(price: 100, min: 90);
        User.Become(Roles.Seller);
        var cheap = Order(product, 2, 85, Pay(Cash, 170));

        Assert.Equal("Нарх аз ҳадди ақал паст аст, иҷозати мудир лозим", (await Fails(400, () => Sell(cheap))).Message);
        await Fails(400, () => Sell(cheap with { ApproverPin = "0000" }));
        Assert.Equal(0, await SalesCount());

        Assert.Equal("Manager", (await Sell(cheap with { ApproverPin = TestUsers.ManagerPin })).Data!.ApprovedByName);

        User.Become(Roles.Manager); // мудир разрешает сам себе
        Assert.Equal("Manager", (await Sell(Order(product, 1, 50, Pay(Cash, 50)))).Data!.ApprovedByName);
        Assert.Null((await Sell(Order(product, 1, 90, Pay(Cash, 90)))).Data!.ApprovedByName);
    }

    [Fact]
    public async Task Debt_needs_a_customer_and_everything_must_exist()
    {
        var product = await NewProduct();
        await Fails(400, () => Sell(Order(product, 1, 100) with { Debt = new SaleDebtInputDto(100) }));
        await Fails(404, () => Sell(Debt(product, 1, 100, customer: 999, debt: 100)));
        await Fails(404, () => Sell(Order(999, 1, 100, Pay(Cash, 100))));
        await Fails(400, () => Sell(Order(product, 1, 100, Pay(777, 100))));
        await Fails(400, () => Sell(Order(product, 1, 100, Pay(Cash, 99))));
        await Fails(400, () => Sell(Order(product, 1, 100, Pay(Cash, 100)) with { ClientId = Guid.Empty }));
        Assert.Equal((0, 100m), (await SalesCount(), (await Product(product)).Quantity));
    }

    [Fact]
    public async Task Stock_may_go_negative_but_the_seller_is_warned()
    {
        var product = await NewProduct("Семент", quantity: 2);
        var sale = (await Sell(Order(product, 5, 100, Pay(Cash, 500)))).Data!;
        Assert.Contains("Семент", Assert.Single(sale.Warnings));
        Assert.Contains("-3", sale.Warnings[0]);
        Assert.Equal(-3m, (await Product(product)).Quantity);
        await AssertStockIsConsistent();
    }

    [Fact]
    public async Task Failure_at_the_last_step_rolls_back_everything()
    {
        var product = await NewProduct(quantity: 10);
        var customer = await NewCustomer();
        await Sql("""
            CREATE FUNCTION fail_ledger() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'disk full'; END $$;
            CREATE TRIGGER fail_ledger BEFORE INSERT ON customer_ledger_entries FOR EACH ROW EXECUTE FUNCTION fail_ledger();
            """);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => Sell(Debt(product, 1, 100, customer, 60, null, Pay(Cash, 40))));
        Assert.Contains("disk full", Assert.IsType<PostgresException>(error.InnerException).Message);

        Assert.Equal(0, await SalesCount());
        Assert.Equal(0, await Query(db => db.SalePayments.CountAsync()));
        Assert.Equal(1, await Query(db => db.StockMovements.CountAsync())); // только начальный остаток
        Assert.Equal(10m, (await Product(product)).Quantity);

        await Sql("DROP TRIGGER fail_ledger ON customer_ledger_entries");
        Assert.Equal(1, (await Sell(Debt(product, 1, 100, customer, 100))).Data!.Number); // и номер не потерян
    }

    [Theory]
    [InlineData("2027-01-03T18:30:00Z", "2027-01-03")] // 23:30 по Душанбе
    [InlineData("2027-01-03T19:30:00Z", "2027-01-04")] // 00:30 по Душанбе
    public async Task Sale_near_midnight_belongs_to_the_right_day(string utc, string day)
    {
        var product = await NewProduct();
        Clock.UtcNow = DateTimeOffset.Parse(utc).UtcDateTime;
        Assert.Equal(DateOnly.Parse(day), (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!.ShopDate);
    }

    [Fact]
    public async Task Offline_sale_keeps_its_own_day_and_numbers_start_from_one_each_day()
    {
        var product = await NewProduct();
        var yesterday = new DateTimeOffset(2027, 1, 3, 17, 0, 0, TimeSpan.FromHours(5));
        var today = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        var offline = (await Sell(Order(product, 1, 100, Pay(Cash, 100)) with { CreatedAt = yesterday })).Data!;
        var tooOld = (await Sell(Order(product, 1, 100, Pay(Cash, 100)) with { CreatedAt = yesterday.AddDays(-30) })).Data!;

        Assert.Equal((new DateOnly(2027, 1, 3), 1, yesterday.UtcDateTime), (offline.ShopDate, offline.Number, offline.CreatedAt));
        Assert.Equal(Clock.UtcNow, offline.SyncedAt);
        Assert.Equal((today.ShopDate, 2), (tooOld.ShopDate, tooOld.Number));
    }

    [Fact]
    public async Task Seller_sees_only_his_own_sales_and_never_the_cost()
    {
        var product = await NewProduct();
        User.Become(Roles.Manager);
        var foreign = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        Assert.Equal(60m, foreign.Items.Single().CostPrice);

        User.Become(Roles.Seller);
        var own = (await Sell(Order(product, 1, 100, Pay(Cash, 100)))).Data!;
        Assert.Null(own.Items.Single().CostPrice);
        await Fails(403, () => Call((ISaleService s) => s.GetAsync(foreign.Id, default)));
        var list = await Call((ISaleService s) => s.GetListAsync(new SaleFilter { SellerId = TestUsers.ManagerId }, default));
        Assert.Equal([own.Id], list.Data!.Select(s => s.Id));
    }

    [Fact]
    public async Task My_shift_adds_up_money_by_account_without_voided_sales()
    {
        var product = await NewProduct();
        var customer = await NewCustomer();
        User.Become(Roles.Manager);
        await Sell(Order(product, 2, 100, Pay(Cash, 150), Pay(Alif, 50)));
        await Sell(Debt(product, 1, 100, customer, 70, null, Pay(Cash, 30)));
        await Void((await Sell(Order(product, 5, 100, Pay(Cash, 500)))).Data!.Id);

        var shift = (await Call((ISaleService s) => s.GetMyShiftAsync(null, default))).Data!;
        Assert.Equal((2, 300m, 70m, 3), (shift.SalesCount, shift.Total, shift.DebtTotal, shift.Sales.Count));
        Assert.Equal([("Нақд", 180m), ("Alif", 50m)], shift.Payments.Select(p => (p.PaymentAccountName, p.Amount)));
    }
}
