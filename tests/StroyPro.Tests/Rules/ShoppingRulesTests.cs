using StroyPro.Application.Rules;
using StroyPro.Domain.Enums;

namespace StroyPro.Tests.Rules;

public class ShoppingRulesTests
{
    [Theory]
    [InlineData("Краскаи ҷигарӣ", "краска чигари", true)]
    [InlineData("чигари краскаи", "Краскаи ҷигарӣ", true)]
    [InlineData("сафеда", "сафед", true)]
    [InlineData("труба 20", "труба 25", false)]
    [InlineData("труба 20", "труба", false)]
    [InlineData("краскаи сурх", "краскаи сабз", false)]
    [InlineData("кран", "краб", false)]     // короткие слова только точно
    [InlineData("краска краска", "краска сафеда", false)]
    [InlineData("", "", false)]
    public void Same_request_in_other_words(string a, string b, bool same)
    {
        Assert.Equal(same, RequestMatcher.IsSame(a, b));
        Assert.Equal(same, RequestMatcher.IsSame(b, a));
    }

    [Theory]
    [InlineData(30, 0, 14)]
    [InlineData(30, 10, 4)]
    [InlineData(30, 14, 0)]
    [InlineData(31, 14, 1)]      // 14.47 − 14 → 1
    [InlineData(0, 5, 0)]
    [InlineData(30, -3, 17)]     // минус на складе тоже надо закрыть
    [InlineData(7.5, 1.2, 3)]    // 3.5 − 1.2 = 2.3 → 3
    public void Recommendation_covers_fourteen_days(decimal sold, decimal stock, decimal expected) =>
        Assert.Equal(expected, ShoppingListBuilder.Recommend(sold, stock));

    private static ProductInput Product(int id, decimal quantity, decimal minStock = 0, decimal sold = 0) =>
        new(id, $"P{id}", Unit.Bag, quantity, minStock, sold);

    [Fact]
    public void List_joins_reasons_and_puts_most_asked_first()
    {
        var list = ShoppingListBuilder.Build(
            [new(1, "краскаи ҷигарӣ", null, 5), new(2, "P10", 10, 7)],
            [Product(10, 1, minStock: 3), Product(11, 2, minStock: 10), Product(12, 5, sold: 60), Product(13, 100)]);

        Assert.Equal([(10, 2), (null, 1), (11, null), ((int?)12, (int?)null)], list.Select(s => (s.ProductId, s.ProductRequestId)));
        Assert.Equal((7m, SuggestionReason.Requested | SuggestionReason.LowStock), (list[0].SuggestedQuantity, list[0].Reasons));
        Assert.Equal((5m, SuggestionReason.Requested), (list[1].SuggestedQuantity, list[1].Reasons));
        Assert.Equal((8m, SuggestionReason.LowStock), (list[2].SuggestedQuantity, list[2].Reasons));
        Assert.Equal((23m, SuggestionReason.FastSelling, 2m), (list[3].SuggestedQuantity, list[3].Reasons, list[3].SoldPerDay));
    }
}
