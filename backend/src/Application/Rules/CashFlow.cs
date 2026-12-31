namespace Application.Rules;

/// <summary>Движение наличных за день (или несколько дней). Все суммы положительные, знак задаёт формула.</summary>
public record CashFlow
{
    public decimal Sales { get; init; }
    public decimal Refunds { get; init; }
    public decimal DebtPayments { get; init; }
    public decimal Purchases { get; init; }
    public decimal SupplierPayments { get; init; }
    public decimal Expenses { get; init; }
    /// <summary>Вернулось в кассу при отмене прихода.</summary>
    public decimal PurchaseRefunds { get; init; }
    /// <summary>Вернулось в кассу при отмене расхода.</summary>
    public decimal ExpenseRefunds { get; init; }
    /// <summary>Ака положил в кассу.</summary>
    public decimal PutIn { get; init; }
    /// <summary>Ака взял из кассы.</summary>
    public decimal TakenOut { get; init; }

    public decimal Net =>
        Sales - Refunds + DebtPayments - Purchases + PurchaseRefunds - SupplierPayments - Expenses + ExpenseRefunds
        + PutIn - TakenOut;

    /// <summary>Сколько наличных должно лежать в кассе вечером.</summary>
    public decimal Expected(decimal openingCash) => openingCash + Net;
}
