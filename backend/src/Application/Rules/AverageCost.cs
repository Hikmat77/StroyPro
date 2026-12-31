using Domain.Enums;
using Domain.Rules;

namespace Application.Rules;

/// <summary>Движение товара, как его видит расчёт себестоимости.</summary>
public record CostMovement(StockMovementType Type, decimal Quantity, decimal UnitCost);

/// <summary>Средняя закупочная цена.</summary>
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
            ? Money.RoundCost((oldQuantity * oldAverage + quantity * unitCost) / (oldQuantity + quantity))
            : Money.RoundCost(unitCost);
    }

    /// <summary>
    /// Средняя цена заново по всей истории товара. Нужна при отмене прихода: из истории убирают его движения,
    /// и получается цена, как будто этого прихода никогда не было. Вычесть его сумму из текущей средней нельзя:
    /// если часть товара уже продана, цена исказилась бы и могла стать отрицательной.
    /// </summary>
    /// <param name="movements">Движения в порядке записи, без отменённых приходов.</param>
    /// <returns>null — в истории не осталось ни одной закупочной цены.</returns>
    public static decimal? Replay(IEnumerable<CostMovement> movements)
    {
        decimal quantity = 0;
        decimal? average = null;
        foreach (var movement in movements)
        {
            average = movement.Type switch
            {
                StockMovementType.Purchase or StockMovementType.Opening =>
                    AfterPurchase(quantity, average ?? 0, movement.Quantity, movement.UnitCost),
                StockMovementType.CostChange => movement.UnitCost,
                _ => average
            };
            quantity += movement.Quantity;
        }
        return average;
    }
}
