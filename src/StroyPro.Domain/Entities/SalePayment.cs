namespace StroyPro.Domain.Entities;

/// <summary>Оплата продажи. При отмене добавляется запись с минусом на день отмены.</summary>
public class SalePayment : IAppendOnly
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public int PaymentAccountId { get; set; }
    public PaymentAccount PaymentAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    /// <summary>День, когда деньги реально пришли или вернулись.</summary>
    public DateOnly ShopDate { get; set; }
    public DateTime CreatedAt { get; set; }
}
