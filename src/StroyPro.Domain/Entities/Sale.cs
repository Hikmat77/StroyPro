using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

public class Sale : INeverDeleted
{
    public int Id { get; set; }
    /// <summary>Создаёт устройство: повтор с тем же ClientId не создаёт вторую продажу.</summary>
    public Guid ClientId { get; set; }
    /// <summary>Номер продажи за день: 1, 2, 3…</summary>
    public int Number { get; set; }
    public DateOnly ShopDate { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int SellerId { get; set; }
    public AppUser Seller { get; set; } = null!;
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal PaidTotal { get; set; }
    public decimal DebtAmount { get; set; }
    public SaleStatus Status { get; set; }
    /// <summary>Кто разрешил цену ниже минимальной.</summary>
    public int? ApprovedById { get; set; }
    public AppUser? ApprovedBy { get; set; }
    public string? VoidReason { get; set; }
    public int? VoidedById { get; set; }
    public AppUser? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime SyncedAt { get; set; }
    public List<SaleItem> Items { get; set; } = [];
    public List<SalePayment> Payments { get; set; } = [];
}
