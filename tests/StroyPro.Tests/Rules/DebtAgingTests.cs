using StroyPro.Application.Rules;

namespace StroyPro.Tests.Rules;

public class DebtAgingTests
{
    private static readonly DateOnly Today = new(2027, 1, 20);
    private static DateTime Day(int day) => new(2027, 1, day, 8, 0, 0, DateTimeKind.Utc);
    private static DebtEntry Debt(decimal amount, int day, int? due = null, int? sale = null) =>
        new(amount, sale, false, due is { } d ? new DateOnly(2027, 1, d) : null, Day(day));
    private static DebtEntry Payment(decimal amount, int day) => new(-amount, null, false, null, Day(day));
    private static DebtEntry Void(decimal amount, int day, int sale) => new(-amount, sale, true, null, Day(day));

    [Fact]
    public void Payments_close_the_oldest_debt_first()
    {
        var state = DebtAging.Calculate([Debt(100, 1, due: 10), Debt(200, 5, due: 15), Payment(150, 12)], Today);
        Assert.Equal((150m, 150m, (DateOnly?)new DateOnly(2027, 1, 15)), (state.Balance, state.Overdue, state.OverdueSince));
    }

    [Fact]
    public void Debt_is_overdue_only_after_its_day_has_passed()
    {
        var state = DebtAging.Calculate([Debt(100, 1, due: 20), Debt(50, 2, due: 19), Debt(30, 3)], Today);
        Assert.Equal((180m, 50m), (state.Balance, state.Overdue));
        Assert.Equal((new DateOnly(2027, 1, 19), Today), (state.OverdueSince, state.NextDueDate));
        Assert.Equal(Day(3), state.LastDebtAt);
    }

    [Fact]
    public void Void_closes_the_debt_of_its_own_sale_not_the_oldest()
    {
        var state = DebtAging.Calculate([Debt(100, 1, due: 10, sale: 1), Debt(200, 5, due: 15, sale: 2), Void(200, 6, sale: 2)], Today);
        Assert.Equal((100m, 100m, (DateOnly?)new DateOnly(2027, 1, 10)), (state.Balance, state.Overdue, state.OverdueSince));
    }

    [Fact]
    public void Money_paid_for_a_voided_sale_covers_other_debts()
    {
        // Заплатил 100 (ушли на первую продажу), потом первую отменили: эти 100 гасят вторую
        var state = DebtAging.Calculate([Debt(100, 1, sale: 1), Payment(100, 2), Debt(150, 3, due: 10, sale: 2), Void(100, 4, sale: 1)], Today);
        Assert.Equal((50m, 50m), (state.Balance, state.Overdue));
    }

    [Fact]
    public void Paid_in_advance_means_negative_balance_and_nothing_overdue()
    {
        var state = DebtAging.Calculate([Debt(100, 1, due: 5), Payment(130, 2)], Today);
        Assert.Equal(new DebtState(-30, 0, null, null, null), state);
        Assert.Equal(new DebtState(0, 0, null, null, null), DebtAging.Calculate([], Today));
    }

    [Fact]
    public void Whatsapp_link_has_phone_without_plus_and_encoded_text()
    {
        var link = WhatsAppReminder.Link("+992931234567", "Саид", 1250.5m, new DateOnly(2027, 2, 1))!;
        Assert.StartsWith("https://wa.me/992931234567?text=", link);
        var text = Uri.UnescapeDataString(link.Split("text=")[1]);
        Assert.Contains("Саид", text);
        Assert.Contains("1 250.50 сомонӣ", text);
        Assert.Contains("01.02.2027", text);
        Assert.DoesNotContain(" ", link);
        Assert.Null(WhatsAppReminder.Link(null, "Саид", 100, null));
    }
}
