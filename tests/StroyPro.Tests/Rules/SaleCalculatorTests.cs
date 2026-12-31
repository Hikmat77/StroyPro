using StroyPro.Application.Common;
using StroyPro.Application.Rules;

namespace StroyPro.Tests.Rules;

public class SaleCalculatorTests
{
    private static SaleLine Line(decimal quantity, decimal unit, decimal list = 100, decimal min = 90) => new(quantity, unit, list, min);

    [Fact]
    public void Totals_after_bargaining_and_discount()
    {
        var totals = SaleCalculator.Calculate([Line(3, 95), Line(2.5m, 10.55m, 12, 9)], 11.38m, [200, 50], 50);
        // 285 + 26.375→26.38 − 11.38 = 300
        Assert.Equal(new SaleTotals(Subtotal: 330, Total: 300, MinTotal: 292.5m, PaidTotal: 250, DebtAmount: 50), totals);
        Assert.False(totals.NeedsApproval);
    }

    [Fact]
    public void Every_line_is_rounded_to_the_diram_separately()
    {
        // 0.333 × 10.05 = 3.34665 → 3.35 в каждой строке, вместе 6.70 (а не 6.69)
        Assert.Equal(6.70m, SaleCalculator.Calculate([Line(0.333m, 10.05m), Line(0.333m, 10.05m)], 0, [6.70m], 0).Total);
    }

    [Theory]
    [InlineData(100, 0, false)]
    [InlineData(90, 0, false)]     // ровно минимальная — можно
    [InlineData(89.99, 0, true)]
    [InlineData(95, 5.01, true)]   // скидка опускает ниже минимальной
    public void Approval_is_needed_only_below_the_minimum(decimal unitPrice, decimal discount, bool needed) =>
        Assert.Equal(needed, SaleCalculator.Calculate([Line(1, unitPrice)], discount, [unitPrice - discount], 0).NeedsApproval);

    [Fact]
    public void Minimum_is_checked_for_the_whole_sale_not_for_each_line() =>
        Assert.False(SaleCalculator.Calculate([Line(1, 80), Line(1, 100)], 0, [180], 0).NeedsApproval);

    [Fact]
    public void Free_sale_without_payment_is_possible_but_needs_approval() =>
        Assert.True(SaleCalculator.Calculate([Line(1, 0)], 0, [], 0).NeedsApproval);

    [Theory]
    [InlineData(99.99, 0)]
    [InlineData(100.01, 0)]
    [InlineData(50, 49.99)]
    [InlineData(100, 0.01)]
    public void Payments_plus_debt_must_equal_total_to_the_diram(decimal paid, decimal debt) =>
        Assert.Equal(400, Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([Line(1, 100)], 0, [paid], debt)).StatusCode);

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(-1, 100, 0)]
    [InlineData(1.0001, 100, 0)]
    [InlineData(1, -100, 0)]
    [InlineData(1, 99.999, 0)]
    [InlineData(1, 100, -1)]
    [InlineData(1, 100, 100.01)]
    public void Impossible_input_is_rejected(decimal quantity, decimal price, decimal discount) =>
        Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([Line(quantity, price)], discount, [100], 0));

    [Fact]
    public void Negative_or_zero_payment_is_rejected()
    {
        Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([Line(1, 100)], 0, [150, -50], 0));
        Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([Line(1, 100)], 0, [100, 0], 0));
        Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([Line(1, 100)], 0, [150], -50));
        Assert.Throws<BusinessException>(() => SaleCalculator.Calculate([], 0, [], 0));
    }
}
