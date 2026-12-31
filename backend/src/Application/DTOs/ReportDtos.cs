using Domain.Enums;

namespace Application.DTOs;

/// <summary>Прибыль (GrossProfit, NetProfit) видит только Admin; мудиру приходит null.</summary>
public record DayTotalsDto
{
    public DateOnly ShopDate { get; init; }
    public int SalesCount { get; init; }
    public decimal Revenue { get; init; }
    public decimal? GrossProfit { get; init; }
    public decimal Expenses { get; init; }
    public decimal? NetProfit { get; init; }
    public decimal CashReceived { get; init; }
    public decimal TransferReceived { get; init; }
    public decimal NewDebts { get; init; }
    public decimal DebtPayments { get; init; }
}

public record DashboardDto
{
    public required DayTotalsDto Today { get; init; }
    public required DayTotalsDto Yesterday { get; init; }
    public decimal AverageCheckToday { get; init; }
    /// <summary>Сколько наличных сейчас должно быть в кассе.</summary>
    public decimal CashInDrawer { get; init; }
    public decimal CustomerDebtTotal { get; init; }
    public decimal SupplierDebtTotal { get; init; }
    public int LowStockCount { get; init; }
    public int NegativeStockCount { get; init; }
    public int OpenRequestsCount { get; init; }
    public required IReadOnlyList<DayTotalsDto> Last7Days { get; init; }
}

/// <summary>Сколько денег пришло на счёт: от продаж (минус возвраты) и от оплат долгов.</summary>
public record AccountReceiptDto
{
    public int PaymentAccountId { get; init; }
    public string PaymentAccountName { get; init; } = "";
    public bool IsCash { get; init; }
    public decimal FromSales { get; init; }
    public decimal Refunds { get; init; }
    public decimal FromDebts { get; init; }
    public decimal Total => FromSales - Refunds + FromDebts;
}

public record NamedAmountDto
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public decimal Amount { get; init; }
}

public record PeriodReportDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int SalesCount { get; init; }
    public decimal AverageCheck { get; init; }
    public decimal Revenue { get; init; }
    public decimal DiscountTotal { get; init; }
    public int VoidedCount { get; init; }
    public decimal NewDebts { get; init; }
    public decimal DebtPayments { get; init; }
    public decimal Expenses { get; init; }
    public decimal PurchasesTotal { get; init; }
    public decimal SupplierPayments { get; init; }
    public decimal? GrossProfit { get; init; }
    public decimal? NetProfit { get; init; }
    public required IReadOnlyList<AccountReceiptDto> Received { get; init; }
    public required IReadOnlyList<NamedAmountDto> ExpensesByCategory { get; init; }
}

public enum TopBy { Amount, Quantity, Profit }

public record TopProductDto
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public Unit Unit { get; init; }
    public decimal Quantity { get; init; }
    public decimal Amount { get; init; }
    /// <summary>Без учёта скидки на всю продажу: её нельзя точно отнести к одному товару.</summary>
    public decimal? Profit { get; init; }
}

public record SlowProductDto
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public Unit Unit { get; init; }
    public decimal Quantity { get; init; }
    /// <summary>Сколько денег лежит в этом товаре.</summary>
    public decimal StockValue { get; init; }
    public DateOnly? LastSaleDate { get; init; }
}

public record StockAlertDto
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public Unit Unit { get; init; }
    public decimal Quantity { get; init; }
    public decimal MinStock { get; init; }
}

/// <summary>Товар есть, а закупочная цена неизвестна: вся его цена продажи выглядит как прибыль.</summary>
public record NoCostProductDto
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public Unit Unit { get; init; }
    public decimal Quantity { get; init; }
    public decimal SalePrice { get; init; }
}

public record AskedProductDto
{
    public int Id { get; init; }
    public string Text { get; init; } = "";
    public int AskCount { get; init; }
    public DateTime LastAskedAt { get; init; }
}

public record ProductsReportDto
{
    public required IReadOnlyList<TopProductDto> Top { get; init; }
    public required IReadOnlyList<SlowProductDto> Slow { get; init; }
    public required IReadOnlyList<StockAlertDto> Low { get; init; }
    public required IReadOnlyList<StockAlertDto> Negative { get; init; }
    public required IReadOnlyList<AskedProductDto> MostAsked { get; init; }
    /// <summary>«Бе нархи харид»: остаток есть, а себестоимость 0, поэтому прибыль завышена. Только для Admin, мудиру null.</summary>
    public IReadOnlyList<NoCostProductDto>? WithoutCost { get; init; }
    /// <summary>Сколько таких товаров всего (список ограничен take).</summary>
    public int? WithoutCostCount { get; init; }
}

public record SellerReportDto
{
    public int SellerId { get; init; }
    public string SellerName { get; init; } = "";
    public int SalesCount { get; init; }
    public decimal Total { get; init; }
    public decimal Discount { get; init; }
    public decimal Debts { get; init; }
    public int VoidedCount { get; init; }
    public decimal? Profit { get; init; }
}

public record HourPointDto
{
    public int Hour { get; init; }
    public int SalesCount { get; init; }
    public decimal Revenue { get; init; }
}

public record CategoryPointDto
{
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = "";
    public decimal Revenue { get; init; }
    public decimal? Profit { get; init; }
}

public record ChartsDto
{
    public required IReadOnlyList<DayTotalsDto> ByDay { get; init; }
    public required IReadOnlyList<HourPointDto> ByHour { get; init; }
    public required IReadOnlyList<CategoryPointDto> ByCategory { get; init; }
}
