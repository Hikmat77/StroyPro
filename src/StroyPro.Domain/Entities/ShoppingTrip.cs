using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Поездка на базар.</summary>
public class ShoppingTrip : INeverDeleted
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public DateOnly PlannedDate { get; set; }
    public ShoppingTripStatus Status { get; set; }
    public int CreatedById { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public List<ShoppingTripItem> Items { get; set; } = [];
}
