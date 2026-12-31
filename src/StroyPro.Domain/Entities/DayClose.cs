namespace StroyPro.Domain.Entities;

/// <summary>Закрытие кассы за день магазина.</summary>
public class DayClose : INeverDeleted
{
    public int Id { get; set; }
    public DateOnly ShopDate { get; set; }
    /// <summary>Сколько наличных было утром = CountedCash предыдущего закрытия.</summary>
    public decimal OpeningCash { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal Difference { get; set; }
    public string? Note { get; set; }
    public int ClosedById { get; set; }
    public AppUser ClosedBy { get; set; } = null!;
    public DateTime ClosedAt { get; set; }
}
