using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;

namespace StroyPro.Tests.Rules;

public class DomainRulesTests
{
    [Theory]
    [InlineData("0.005", "0.01")]
    [InlineData("0.004", "0.00")]
    [InlineData("2.345", "2.35")]
    [InlineData("-2.345", "-2.35")]
    public void Money_is_rounded_half_away_from_zero(string input, string expected) =>
        Assert.Equal(decimal.Parse(expected), Money.Round(decimal.Parse(input)));

    [Fact]
    public void Line_total_is_quantity_times_price_to_the_diram() =>
        Assert.Equal(33.34m, Money.Line(2.525m, 13.205m)); // 33.342625

    [Fact]
    public void Money_with_three_decimals_is_not_exact()
    {
        Assert.True(Money.IsExact(10.25m));
        Assert.False(Money.IsExact(10.255m));
    }

    [Fact]
    public void Quantity_is_exact_up_to_a_gram()
    {
        Assert.True(StockRules.IsExact(2.505m));
        Assert.False(StockRules.IsExact(2.5055m));
    }

    [Theory]
    [InlineData(StockMovementType.Sale, -1, true)]
    [InlineData(StockMovementType.Sale, 1, false)]
    [InlineData(StockMovementType.Purchase, -1, false)]
    [InlineData(StockMovementType.SaleVoid, 1, true)]
    [InlineData(StockMovementType.Adjustment, -1, true)]
    [InlineData(StockMovementType.Adjustment, 0, false)]
    public void Movement_sign_matches_its_type(StockMovementType type, int quantity, bool valid) =>
        Assert.Equal(valid, StockRules.HasValidSign(type, quantity));

    [Theory]
    [InlineData("  Краскаи   ҶИГАРӢ ", "краскаи чигари")]
    [InlineData("Қубури обӣ", "кубури оби")]
    [InlineData(null, "")]
    public void Search_text_ignores_case_spaces_and_tajik_letters(string? input, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(input));

    [Theory]
    [InlineData("93 123-45-67", "+992931234567")]
    [InlineData("+992 93 1234567", "+992931234567")]
    [InlineData("00992931234567", "+992931234567")]
    [InlineData("12345", null)]
    [InlineData("+79161234567", null)]
    [InlineData(null, null)]
    public void Phone_is_normalized(string? input, string? expected) =>
        Assert.Equal(expected, PhoneNumber.Normalize(input));
}
