namespace Domain.Entities;

/// <summary>Оплата прихода. При отмене добавляется запись с минусом на день отмены.</summary>
public class PurchasePayment : IAppendOnly
{
    public int Id { get; set; }
    public int PurchaseId { get; set; }
    public Purchase Purchase { get; set; } = null!;
    public int PaymentAccountId { get; set; }
    public PaymentAccount PaymentAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    /// <summary>День, когда деньги реально ушли или вернулись.</summary>
    public DateOnly ShopDate { get; set; }
    public DateTime CreatedAt { get; set; }
}
