using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class CustomerDebtTests : SaleTest
{
    private static LedgerPaymentInputDto Payment(decimal amount, bool confirm = false, int account = Cash) =>
        new(Guid.NewGuid(), account, amount, confirm);

    private Task<GenericResponse<LedgerResultDto>> PayDebt(int customer, LedgerPaymentInputDto dto) =>
        Call((ICustomerService s) => s.PayAsync(customer, dto, default));

    private async Task<int> CustomerWithDebt(decimal debt, DateOnly? due = null)
    {
        var product = await NewProduct("Мол " + Guid.NewGuid(), price: debt, min: 0);
        var customer = await NewCustomer();
        await Sell(Debt(product, 1, debt, customer, debt, due));
        return customer;
    }

    [Fact]
    public async Task Payment_reduces_the_debt_and_ledger_shows_running_balance()
    {
        var customer = await CustomerWithDebt(300);
        User.Become(Roles.Seller);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);
        Assert.Equal(180m, (await PayDebt(customer, Payment(120))).Data!.BalanceAfter);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);
        Assert.Equal(0m, (await PayDebt(customer, Payment(180, account: Alif))).Data!.BalanceAfter);

        var ledger = (await Call((ICustomerService s) => s.GetLedgerAsync(customer, new PagedQuery(), default))).Data!;
        Assert.Equal([("Payment", -180m, 0m, "Alif"), ("Payment", -120m, 180m, "Нақд"), ("Debt", 300m, 300m, null)],
            ledger.Select(e => (e.Type, e.Amount, e.BalanceAfter, e.PaymentAccountName)));
        Assert.Equal(2, await Query(db => db.AuditLogs.CountAsync(a => a.Action == "Payment")));
    }

    [Fact]
    public async Task Paying_more_than_the_debt_needs_confirmation()
    {
        var customer = await CustomerWithDebt(100);
        await Fails(409, () => PayDebt(customer, Payment(100.01m)));
        Assert.Equal(100m, await Balance(customer));
        Assert.Equal(-20m, (await PayDebt(customer, Payment(120, confirm: true))).Data!.BalanceAfter);
    }

    [Fact]
    public async Task Wrong_payment_is_rejected()
    {
        var customer = await CustomerWithDebt(100);
        await Fails(400, () => PayDebt(customer, Payment(0)));
        await Fails(400, () => PayDebt(customer, Payment(-5)));
        await Fails(400, () => PayDebt(customer, Payment(5, account: 777)));
        await Fails(400, () => PayDebt(customer, Payment(5) with { ClientId = Guid.Empty }));
        await Fails(404, () => PayDebt(9999, Payment(5)));
        Assert.Equal(100m, await Balance(customer));
    }

    [Fact]
    public async Task Same_payment_sent_five_times_at_once_is_counted_once()
    {
        var customer = await CustomerWithDebt(100);
        var payment = Payment(40);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PayDebt(customer, payment)));
        Assert.Single(results, r => r.StatusCode == 201);
        Assert.All(results, r => Assert.Equal((-40m, 60m), (r.Data!.Amount, r.Data.BalanceAfter)));
        Assert.Equal(60m, await Balance(customer));
    }

    [Fact]
    public async Task Two_different_payments_at_once_cannot_exceed_the_debt()
    {
        var customer = await CustomerWithDebt(100);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { return (await PayDebt(customer, Payment(70))).StatusCode; }
            catch (BusinessException e) { return e.StatusCode; }
        }));
        Assert.Equal([201, 409, 409, 409], results.Order());
        Assert.Equal(30m, await Balance(customer));
    }

    [Fact]
    public async Task Voiding_a_partly_paid_debt_sale_leaves_the_customer_in_credit()
    {
        var product = await NewProduct();
        var customer = await NewCustomer();
        var sale = (await Sell(Debt(product, 1, 100, customer, 100))).Data!;
        await PayDebt(customer, Payment(30));
        await Void(sale.Id);
        Assert.Equal(-30m, await Balance(customer)); // магазин должен вернуть 30
    }

    [Fact]
    public async Task Old_debt_from_the_notebook_is_added_as_adjustment()
    {
        var customer = await NewCustomer();
        var dto = new LedgerAdjustmentInputDto(Guid.NewGuid(), 450, "Аз дафтари кӯҳна", new DateOnly(2027, 1, 2));
        await Call((ICustomerService s) => s.AdjustAsync(customer, dto, default));
        await Call((ICustomerService s) => s.AdjustAsync(customer, dto, default)); // повтор
        Assert.Equal(450m, await Balance(customer));
    }

    [Fact]
    public async Task Debtors_list_shows_overdue_and_whatsapp_link()
    {
        var late = await CustomerWithDebt(300, due: new DateOnly(2027, 1, 1));
        var inTime = await CustomerWithDebt(500, due: new DateOnly(2027, 2, 1));
        var paid = await CustomerWithDebt(50);
        await PayDebt(paid, Payment(50));
        await PayDebt(late, Payment(100));
        await Call((ICustomerService s) => s.UpdateAsync(late, new SaveCustomerDto("Саид", "93 123 45 67"), default));

        var debtors = (await Call((ICustomerService s) => s.GetDebtorsAsync(new DebtorFilter(), default))).Data!;
        Assert.Equal([late, inTime], debtors.Select(d => d.Id));
        Assert.Equal((200m, 200m, 3), (debtors[0].Balance, debtors[0].OverdueAmount, debtors[0].DaysOverdue));
        Assert.StartsWith("https://wa.me/992931234567?text=", debtors[0].WhatsAppUrl);
        Assert.Equal((0m, (DateOnly?)new DateOnly(2027, 2, 1), null), (debtors[1].OverdueAmount, debtors[1].NextDueDate, debtors[1].WhatsAppUrl));

        var overdue = await Call((ICustomerService s) => s.GetDebtorsAsync(new DebtorFilter { OverdueOnly = true }, default));
        Assert.Equal([late], overdue.Data!.Select(d => d.Id));
    }

    [Fact]
    public async Task Customers_are_found_by_name_village_or_phone_and_by_debt()
    {
        async Task<int> New(string name, string? phone, string village) => (await Call((ICustomerService s) =>
            s.CreateAsync(new SaveCustomerDto(name, phone, village), default))).Data!.Id;
        async Task<int[]> Find(string? text = null, bool? debt = null) => (await Call((ICustomerService s) =>
            s.GetListAsync(new CustomerFilter { Search = text, HasDebt = debt }, default))).Data!.Select(c => c.Id).ToArray();

        var first = await New("Ҷамшед Раҳимов", "931112233", "Лангар");
        var second = await New("Ҷамшед Каримов", null, "Сафедорон");
        Assert.Equal([first], await Find("чамшед лангар"));
        Assert.Equal([first], await Find("1112233"));
        await Fails(409, () => New("Дигар", "+992 93 111 22 33", "Лангар"));

        var product = await NewProduct();
        await Sell(Debt(product, 1, 100, second, 100));
        Assert.Equal([second], await Find(debt: true));
        Assert.Equal([first], await Find(debt: false));
        await Fails(409, () => Call((ICustomerService s) => s.UpdateAsync(second, new SaveCustomerDto("Ҷамшед", IsActive: false), default)));
    }
}
