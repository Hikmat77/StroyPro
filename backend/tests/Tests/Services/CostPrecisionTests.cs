using Microsoft.EntityFrameworkCore;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;
using Tests.Support;

namespace Tests.Services;

public class CostPrecisionTests : SaleTest
{
    [Fact]
    public async Task Cheap_goods_keep_four_digits_of_cost_and_profit_is_right()
    {
        // 1000 гаек по 0.13 и 1000 по 0.14 → 0.135; при двух знаках было бы 0.14 и прибыль на 5 сомони меньше
        var nut = await NewProduct("Гайка М6", price: 0.20m, min: 0.15m, quantity: 1000, cost: 0.13m, unit: Unit.Piece);
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), null,
            [new(nut, null, 1000, 0.14m)], [Pay(Cash, 140)]), default));
        Assert.Equal(0.135m, (await Product(nut)).AverageCost);

        var sale = (await Sell(Order(nut, 1000, 0.20m, Pay(Cash, 200)))).Data!;
        Assert.Equal((0.135m, 200m), (sale.Items.Single().CostPrice, sale.Total));
        Assert.Equal(0.135m, await Query(db => db.StockMovements.Where(m => m.Type == StockMovementType.Sale).Select(m => m.UnitCost).SingleAsync()));
        Assert.Equal(65m, (await Call((IReportService s) => s.GetPeriodAsync(null, null, default))).Data!.GrossProfit);
    }
}
