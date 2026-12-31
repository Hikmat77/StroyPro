namespace StroyPro.Domain.Entities;

public class PurchasePayment : IAppendOnly
{
    public int Id { get; set; }
    public int PurchaseId { get; set; }
    public Purchase Purchase { get; set; } = null!;
    public int PaymentAccountId { get; set; }
    public PaymentAccount PaymentAccount { get; set; } = null!;
    public decimal Amount { get; set; }
}
