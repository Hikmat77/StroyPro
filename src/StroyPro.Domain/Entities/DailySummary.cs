namespace StroyPro.Domain.Entities;

/// <summary>
/// Готовые итоги дня для быстрого дашборда. Это кэш: любая операция за этот день удаляет строку,
/// и тогда итоги считаются заново из первичных записей.
/// </summary>
public class DailySummary
{
    public DateOnly ShopDate { get; set; }
    public decimal Revenue { get; set; }
    public decimal GrossProfit { get; set; }
    public decimal Expenses { get; set; }
    public int SalesCount { get; set; }
    public decimal CashReceived { get; set; }
    public decimal TransferReceived { get; set; }
    public decimal NewDebts { get; set; }
    public decimal DebtPayments { get; set; }
    public DateTime ComputedAt { get; set; }
}
