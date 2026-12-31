using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Журнал долга магазина поставщику. Баланс = сумма Amount.</summary>
public class SupplierLedgerEntry : IAppendOnly
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public SupplierLedgerType Type { get; set; }
    public decimal Amount { get; set; }
    public int? PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }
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
