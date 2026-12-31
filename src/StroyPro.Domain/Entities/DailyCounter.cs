namespace StroyPro.Domain.Entities;

/// <summary>Последний выданный номер продажи за день.</summary>
public class DailyCounter
{
    public DateOnly ShopDate { get; set; }
    public int LastNumber { get; set; }
}
