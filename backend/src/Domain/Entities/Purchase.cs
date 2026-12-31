using Domain.Enums;

namespace Domain.Entities;

/// <summary>Приход товара.</summary>
public class Purchase : INeverDeleted
{
    public int Id { get; set; }
    public Guid ClientId { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? ShoppingTripId { get; set; }
    public ShoppingTrip? ShoppingTrip { get; set; }
    public DateOnly ShopDate { get; set; }
    public decimal Total { get; set; }
    public decimal PaidTotal { get; set; }
    public decimal DebtAmount { get; set; }
    public string? Note { get; set; }
    public DocumentStatus Status { get; set; }
    public string? VoidReason { get; set; }
    public int? VoidedById { get; set; }
    public AppUser? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public List<PurchaseItem> Items { get; set; } = [];
    public List<PurchasePayment> Payments { get; set; } = [];
}
