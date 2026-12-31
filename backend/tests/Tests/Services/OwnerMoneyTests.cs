using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;
using Tests.Support;

namespace Tests.Services;

/// <summary>«Пули ака»: деньги, взятые из кассы, не должны вычитаться второй раз, когда на них куплен товар.</summary>
public class OwnerMoneyTests : SaleTest
{
    private async Task<decimal> Drawer() =>
        (await Call((IDayCloseService s) => s.PreviewAsync(null, default))).Data!.ExpectedCash;

    private Task<GenericResponse<CashMovementDto>> Move(CashMovementType type, decimal amount) =>
        Call((ICashMovementService s) => s.CreateAsync(new CreateCashMovementDto(Guid.NewGuid(), type, amount, "Ба Душанбе"), default));

    [Fact]
    public async Task Cash_taken_out_and_spent_on_goods_leaves_the_drawer_only_once()
    {
        var product = await NewProduct(quantity: 0);
        await Move(CashMovementType.In, 25_000);
        await Move(CashMovementType.Out, 20_000);
        Assert.Equal(5_000m, await Drawer());

        var purchase = (await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(product, null, 200, 100)], [Pay(OwnerMoney, 20_000)]), default))).Data!;

        Assert.Equal((20_000m, 0m, "Пули ака"), (purchase.PaidTotal, purchase.DebtAmount, purchase.Payments.Single().PaymentAccountName));
        Assert.Equal(5_000m, await Drawer());
        var report = (await Call((IReportService s) => s.GetPeriodAsync(null, null, default))).Data!;
        Assert.Equal(20_000m, report.PurchasesTotal);
        Assert.DoesNotContain(report.Received, r => r.PaymentAccountId == OwnerMoney);
    }

    [Fact]
    public async Task Supplier_and_expenses_can_be_paid_with_it_without_touching_the_drawer()
    {
        var product = await NewProduct();
        var supplier = await NewSupplier();
        await Move(CashMovementType.In, 1_000);
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier, [new(product, null, 1, 300)]), default));
        Assert.Equal(100m, (await Call((ISupplierLedgerService s) =>
            s.PayAsync(supplier, new(Guid.NewGuid(), OwnerMoney, 200), default))).Data!.BalanceAfter);
        await Call((IExpenseService s) => s.CreateAsync(new CreateExpenseDto(Guid.NewGuid(), 1, OwnerMoney, 50), default));

        Assert.Equal(1_000m, await Drawer());
        Assert.Equal(50m, (await Call((IReportService s) => s.GetPeriodAsync(null, null, default))).Data!.Expenses);
    }

    [Fact]
    public async Task Customers_cannot_pay_into_it()
    {
        var product = await NewProduct();
        var customer = await NewCustomer();
        await Fails(400, () => Sell(Order(product, 1, 100, Pay(OwnerMoney, 100))));
        await Fails(400, () => Sell(Order(product, 1, 100, Pay(Cash, 40), Pay(OwnerMoney, 60))));
        await Sell(Debt(product, 1, 100, customer, 100));
        await Fails(400, () => Call((ICustomerService s) => s.PayAsync(customer, new(Guid.NewGuid(), OwnerMoney, 10), default)));
        Assert.Equal((1, 100m), (await SalesCount(), await Balance(customer)));
    }
}
