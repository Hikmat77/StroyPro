using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>«Нест»: покупатель спросил, а товара нет.</summary>
public class ProductRequest : INeverDeleted
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public int AskCount { get; set; }
    public DateTime LastAskedAt { get; set; }
    public string? CustomerPhone { get; set; }
    public ProductRequestStatus Status { get; set; }
    public int CreatedById { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
