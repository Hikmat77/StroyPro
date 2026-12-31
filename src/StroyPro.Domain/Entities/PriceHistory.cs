namespace StroyPro.Domain.Entities;

public class PriceHistory : IAppendOnly
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal OldSalePrice { get; set; }
    public decimal NewSalePrice { get; set; }
    public decimal OldMinPrice { get; set; }
    public decimal NewMinPrice { get; set; }
    public int ChangedById { get; set; }
    public AppUser ChangedBy { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
}
