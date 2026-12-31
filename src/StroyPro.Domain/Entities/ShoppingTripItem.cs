using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

public class ShoppingTripItem
{
    public int Id { get; set; }
    public int TripId { get; set; }
    public ShoppingTrip Trip { get; set; } = null!;
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public int? ProductRequestId { get; set; }
    public ProductRequest? ProductRequest { get; set; }
    public string Text { get; set; } = "";
    public decimal SuggestedQuantity { get; set; }
    public Unit Unit { get; set; }
    public bool IsBought { get; set; }
    public decimal? BoughtQuantity { get; set; }
    public string? Note { get; set; }
}
