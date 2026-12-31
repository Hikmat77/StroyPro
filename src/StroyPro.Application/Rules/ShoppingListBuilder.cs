using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;

namespace StroyPro.Application.Rules;

public record RequestInput(int Id, string Text, int? ProductId, int AskCount);

/// <param name="SoldLast30Days">Сколько продано за 30 дней (без отменённых продаж).</param>
public record ProductInput(int Id, string Name, Unit Unit, decimal Quantity, decimal MinStock, decimal SoldLast30Days);

[Flags]
public enum SuggestionReason { None = 0, Requested = 1, LowStock = 2, FastSelling = 4 }

public record ShoppingSuggestion(int? ProductId, int? ProductRequestId, string Text, Unit Unit, decimal? InStock,
    decimal SoldPerDay, int AskCount, decimal SuggestedQuantity, SuggestionReason Reasons);

/// <summary>Что купить в Душанбе: спрашивали, кончается или быстро продаётся.</summary>
public static class ShoppingListBuilder
{
    public const int HistoryDays = 30;
    public const int CoverDays = 14;

    /// <summary>Чтобы хватило на 14 дней: max(0, ⌈продажи в день × 14 − остаток⌉).</summary>
    public static decimal Recommend(decimal soldLast30Days, decimal inStock) =>
        Math.Max(0, Math.Ceiling(soldLast30Days * CoverDays / HistoryDays - inStock));

    public static IReadOnlyList<ShoppingSuggestion> Build(
        IReadOnlyCollection<RequestInput> openRequests, IReadOnlyCollection<ProductInput> products)
    {
        var requestByProduct = openRequests.Where(r => r.ProductId is not null)
            .GroupBy(r => r.ProductId!.Value).ToDictionary(g => g.Key, g => g.MaxBy(r => r.AskCount)!);
        var result = new List<ShoppingSuggestion>();

        foreach (var request in openRequests.Where(r => r.ProductId is null))
            result.Add(new ShoppingSuggestion(null, request.Id, request.Text, Unit.Piece, null, 0,
                request.AskCount, request.AskCount, SuggestionReason.Requested));

        foreach (var product in products)
        {
            var request = requestByProduct.GetValueOrDefault(product.Id);
            var recommended = Recommend(product.SoldLast30Days, product.Quantity);
            var isLow = StockRules.IsLow(product.Quantity, product.MinStock);

            var reasons = SuggestionReason.None;
            if (request is not null) reasons |= SuggestionReason.Requested;
            if (isLow) reasons |= SuggestionReason.LowStock;
            if (recommended > 0) reasons |= SuggestionReason.FastSelling;
            if (reasons == SuggestionReason.None)
                continue;

            // Кончающийся товар пополняем хотя бы до минимума, а спрошенный — хотя бы на число просьб
            var refill = isLow ? Math.Ceiling(product.MinStock - product.Quantity) : 0;
            var quantity = Math.Max(Math.Max(recommended, refill), request?.AskCount ?? 0);
            result.Add(new ShoppingSuggestion(product.Id, request?.Id, product.Name, product.Unit, product.Quantity,
                Math.Round(product.SoldLast30Days / HistoryDays, 2, MidpointRounding.AwayFromZero),
                request?.AskCount ?? 0, quantity, reasons));
        }

        return result
            .OrderByDescending(s => s.AskCount)
            .ThenByDescending(s => s.Reasons.HasFlag(SuggestionReason.LowStock))
            .ThenByDescending(s => s.SoldPerDay)
            .ThenBy(s => s.Text, StringComparer.Ordinal)
            .ToList();
    }
}
