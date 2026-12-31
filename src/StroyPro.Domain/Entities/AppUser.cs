using Microsoft.AspNetCore.Identity;

namespace StroyPro.Domain.Entities;

/// <summary>Сотрудник. UserName = номер телефона +992XXXXXXXXX.</summary>
public class AppUser : IdentityUser<int>, INeverDeleted
{
    public string FullName { get; set; } = "";
    public string? PinHash { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}
