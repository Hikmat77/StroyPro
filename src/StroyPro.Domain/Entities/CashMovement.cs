using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

/// <summary>Ака взял деньги из кассы (Out) или положил в кассу (In).</summary>
public class CashMovement : IAppendOnly
{
    public int Id { get; set; }
    public Guid ClientId { get; set; }
    public CashMovementType Type { get; set; }
    /// <summary>Всегда больше нуля; направление задаёт Type.</summary>
    public decimal Amount { get; set; }
    public DateOnly ShopDate { get; set; }
    public string Note { get; set; } = "";
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
