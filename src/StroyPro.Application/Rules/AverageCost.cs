using StroyPro.Domain.Rules;

namespace StroyPro.Application.Rules;

/// <summary>Средняя закупочная цена после прихода товара.</summary>
public static class AverageCost
{
    /// <summary>
    /// Старый остаток есть: средняя взвешенная. Остаток нулевой или в минусе: просто цена нового прихода.
    /// </summary>
    public static decimal AfterPurchase(decimal oldQuantity, decimal oldAverage, decimal quantity, decimal unitCost)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        return oldQuantity > 0
            ? Money.Round((oldQuantity * oldAverage + quantity * unitCost) / (oldQuantity + quantity))
            : Money.Round(unitCost);
    }
}
