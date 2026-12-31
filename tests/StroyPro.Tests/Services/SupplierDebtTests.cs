using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class SupplierDebtTests : ShopTest
{
    private Task<GenericResponse<LedgerResultDto>> PaySupplier(int supplier, LedgerPaymentInputDto dto) =>
        Call((ISupplierLedgerService s) => s.PayAsync(supplier, dto, default));

    private async Task<decimal> Balance(int supplier) =>
        (await Call((ISupplierService s) => s.GetAsync(supplier, default))).Data!.Balance;

    private async Task<int> SupplierWithDebt(decimal debt)
    {
        var supplier = await NewSupplier();
        var product = await NewProduct();
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier,
            [new(product, null, 1, debt)]), default));
        return supplier;
    }

    [Fact]
    public async Task Our_debt_is_paid_in_parts_and_shown_in_the_ledger()
    {
        var supplier = await SupplierWithDebt(1000);
        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        Assert.Equal(400m, (await PaySupplier(supplier, new(Guid.NewGuid(), Cash, 600))).Data!.BalanceAfter);
        await Fails(409, () => PaySupplier(supplier, new(Guid.NewGuid(), Cash, 401)));
        Assert.Equal(400m, await Balance(supplier));

        var ledger = (await Call((ISupplierLedgerService s) => s.GetLedgerAsync(supplier, new PagedQuery(), default))).Data!;
        Assert.Equal([("Payment", -600m, 400m), ("Debt", 1000m, 1000m)], ledger.Select(e => (e.Type, e.Amount, e.BalanceAfter)));
    }

    [Fact]
    public async Task Same_payment_sent_five_times_at_once_is_counted_once()
    {
        var supplier = await SupplierWithDebt(1000);
        var payment = new LedgerPaymentInputDto(Guid.NewGuid(), Cash, 300);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PaySupplier(supplier, payment)));
        Assert.Single(results, r => r.StatusCode == 201);
        Assert.Equal(700m, await Balance(supplier));
    }

    [Fact]
    public async Task Different_payments_at_once_cannot_exceed_the_debt()
    {
        var supplier = await SupplierWithDebt(1000);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { return (await PaySupplier(supplier, new(Guid.NewGuid(), Cash, 700))).StatusCode; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([201, 409, 409, 409], results.Order());
        Assert.Equal(300m, await Balance(supplier));
    }

    [Fact]
    public async Task Adjustment_and_debt_filter_work()
    {
        var supplier = await NewSupplier("Корвон");
        await NewSupplier("Султони Кабир");
        await Call((ISupplierLedgerService s) => s.AdjustAsync(supplier, new(Guid.NewGuid(), 250, "Қарзи кӯҳна"), default));
        var list = await Call((ISupplierService s) => s.GetListAsync(new SupplierFilter { HasDebt = true }, default));
        Assert.Equal([(supplier, 250m)], list.Data!.Select(s => (s.Id, s.Balance)));
    }
}
