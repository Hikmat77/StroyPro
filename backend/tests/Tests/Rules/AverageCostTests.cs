using Application.Rules;
using Domain.Enums;

namespace Tests.Rules;

public class AverageCostTests
{
    [Theory]
    [InlineData(10, 50, 10, 60, 55)]
    [InlineData(100, 61.20, 50, 64.50, 62.30)]
    [InlineData(3, 10, 1, 10.05, 10.0125)]
    [InlineData(1, 0.01, 1, 0.02, 0.015)]
    [InlineData(2, 0.01, 1, 0.02, 0.0133)] // 0.01333…
    [InlineData(7, 0.01, 1, 0.0122, 0.0103)] // 0.010275 → вверх
    [InlineData(2.5, 4, 0.5, 10, 5)]
    [InlineData(0, 50, 5, 60, 60)]         // склад пуст: старая цена не влияет
    [InlineData(-5, 50, 10, 60, 60)]       // склад в минусе
    [InlineData(10, 0, 10, 60, 30)]
    public void Average_after_purchase(decimal oldQty, decimal oldAvg, decimal qty, decimal cost, decimal expected) =>
        Assert.Equal(expected, AverageCost.AfterPurchase(oldQty, oldAvg, qty, cost));

    private static CostMovement In(decimal quantity, decimal cost) => new(StockMovementType.Purchase, quantity, cost);
    private static CostMovement Out(decimal quantity) => new(StockMovementType.Sale, -quantity, 1);

    [Fact]
    public void Replay_gives_the_same_average_as_step_by_step()
    {
        Assert.Equal(55m, AverageCost.Replay([new(StockMovementType.Opening, 10, 50), In(10, 60)]));
        Assert.Equal(57m, AverageCost.Replay([new(StockMovementType.Opening, 10, 50), In(10, 60), Out(5), In(10, 60)])); // (15·55 + 10·60) / 25
        Assert.Equal(60m, AverageCost.Replay([new(StockMovementType.Opening, 10, 50), Out(12), In(10, 60)])); // склад был в минусе
        Assert.Equal(50m, AverageCost.Replay([In(10, 50), new(StockMovementType.Adjustment, -3, 0), new(StockMovementType.SaleVoid, 2, 9)]));
        Assert.Equal(45m, AverageCost.Replay([In(10, 50), new(StockMovementType.CostChange, 0, 40), In(10, 50)]));
    }

    [Fact]
    public void Replay_without_any_price_is_unknown()
    {
        Assert.Null(AverageCost.Replay([]));
        Assert.Null(AverageCost.Replay([Out(3), new(StockMovementType.Adjustment, 5, 0)]));
    }

    [Fact]
    public void Zero_quantity_is_an_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AverageCost.AfterPurchase(0, 0, 0, 10));
}
