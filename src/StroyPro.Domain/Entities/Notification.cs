using StroyPro.Domain.Enums;

namespace StroyPro.Domain.Entities;

public class Notification
{
    public int Id { get; set; }
    public NotificationKind Kind { get; set; }
    public DateOnly ShopDate { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string ForRole { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}
