using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Журнал долга клиента. Баланс = сумма Amount (+ долг растёт, − уменьшается).</summary>
public class CustomerLedgerEntry : IAppendOnly
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public CustomerLedgerType Type { get; set; }
    public decimal Amount { get; set; }
    public int? SaleId { get; set; }
    public Sale? Sale { get; set; }
    public int? PaymentAccountId { get; set; }
    public PaymentAccount? PaymentAccount { get; set; }
    public DateOnly? DueDate { get; set; }
    public Guid? ClientId { get; set; }
    public string? Note { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public DateOnly ShopDate { get; set; }
    public DateTime CreatedAt { get; set; }
}
