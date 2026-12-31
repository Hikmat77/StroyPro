using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Строка продажи. Имя, цены и себестоимость — копии на момент продажи.</summary>
public class SaleItem : IAppendOnly
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ProductName { get; set; } = "";
    public Unit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal ListPrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public decimal LineTotal { get; set; }
}
