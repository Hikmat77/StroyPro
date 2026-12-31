using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

public class Product : INeverDeleted
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Код и имя в виде для поиска (см. SearchText).</summary>
    public string SearchName { get; set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public Unit Unit { get; set; }
    public decimal SalePrice { get; set; }
    public decimal MinPrice { get; set; }
    /// <summary>Средняя закупочная цена. Меняется только при приходе товара.</summary>
    public decimal AverageCost { get; set; }
    /// <summary>Остаток (кэш суммы движений). Меняется только вместе с StockMovement.</summary>
    public decimal Quantity { get; set; }
    public decimal MinStock { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>Системный столбец xmin: защита от одновременного изменения.</summary>
    public uint Version { get; set; }
}
