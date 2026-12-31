using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Одно движение склада. Сумма Quantity по товару = остаток.</summary>
public class StockMovement : IAppendOnly
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public StockMovementType Type { get; set; }
    /// <summary>Со знаком: + пришло, − ушло.</summary>
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public StockRefType RefType { get; set; }
    public int? RefId { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}
