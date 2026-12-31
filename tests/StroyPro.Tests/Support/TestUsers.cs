using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;

namespace StroyPro.Tests.Support;

/// <summary>Три сотрудника, которые есть в каждой тестовой базе.</summary>
public static class TestUsers
{
    public const string Password = "test-pass-1";
    public const string AdminPhone = "+992900000001", ManagerPhone = "+992900000002", SellerPhone = "+992900000003";
    public const string AdminPin = "111111", ManagerPin = "2222";
    public const int AdminId = 1, ManagerId = 2, SellerId = 3;

    public static async Task SeedAsync(IServiceProvider services)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        foreach (var (phone, role, pin) in new[]
                 {
                     (AdminPhone, Roles.Admin, AdminPin), (ManagerPhone, Roles.Manager, ManagerPin), (SellerPhone, Roles.Seller, null)
                 })
        {
            var user = new AppUser { UserName = phone, FullName = role, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
            if (pin is not null)
                user.PinHash = users.PasswordHasher.HashPassword(user, pin);
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }
    }
}

/// <summary>Кто «вошёл» в тестах сервисов.</summary>
public class TestCurrentUser : ICurrentUser
{
    public int? IdOrNull { get; private set; } = TestUsers.AdminId;
    public string? Role { get; private set; } = Roles.Admin;

    public void Become(string role) => (IdOrNull, Role) = role switch
    {
        Roles.Admin => (TestUsers.AdminId, role),
        Roles.Manager => (TestUsers.ManagerId, role),
        _ => ((int?)TestUsers.SellerId, Roles.Seller)
    };
}

public class TestTimeProvider : TimeProvider
{
    /// <summary>4 января 2027, 12:00 по Душанбе.</summary>
    public DateTime UtcNow { get; set; } = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

    public override DateTimeOffset GetUtcNow() => new(UtcNow);
}
