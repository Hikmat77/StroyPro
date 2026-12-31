using Domain.Enums;

namespace Domain.Rules;

public static class StockRules
{
    public const int QuantityDecimals = 3;

    /// <summary>Количество хранится с точностью до 0.001 (граммы, миллиметры).</summary>
    public static bool IsExact(decimal quantity) => Math.Round(quantity, QuantityDecimals) == quantity;

    /// <summary>Знак движения: приход плюс, продажа и отмена прихода минус. Корректировка может быть любой, смена себестоимости склад не меняет.</summary>
    public static bool HasValidSign(StockMovementType type, decimal quantity) => type switch
    {
        StockMovementType.Purchase or StockMovementType.SaleVoid or StockMovementType.Return => quantity > 0,
        StockMovementType.Sale or StockMovementType.PurchaseVoid => quantity < 0,
        StockMovementType.CostChange => quantity == 0,
        _ => quantity != 0
    };

    public static bool IsLow(decimal quantity, decimal minStock) => quantity <= minStock;

    public static bool IsNegative(decimal quantity) => quantity < 0;
}
