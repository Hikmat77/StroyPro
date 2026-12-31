using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;

namespace StroyPro.Infrastructure.Data;

/// <summary>Миграции и начальные справочники при старте. Повторный запуск ничего не дублирует.</summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(ct);
        await SeedReferenceDataAsync(db, ct);
        await SeedRolesAsync(scope.ServiceProvider);
        await SeedAdminAsync(scope.ServiceProvider);
    }

    private static async Task SeedReferenceDataAsync(AppDbContext db, CancellationToken ct)
    {
        if (!await db.PaymentAccounts.AnyAsync(ct))
            db.PaymentAccounts.AddRange(
                new PaymentAccount { Name = "Нақд", IsCash = true, SortOrder = 1 },
                new PaymentAccount { Name = "Alif", SortOrder = 2 },
                new PaymentAccount { Name = "DC", SortOrder = 3 },
                new PaymentAccount { Name = "Дигар", SortOrder = 4 });

        if (!await db.ExpenseCategories.AnyAsync(ct))
            db.ExpenseCategories.AddRange(Named("Роҳкиро", "Иҷора", "Музд", "Барқ", "Дигар")
                .Select(x => new ExpenseCategory { Name = x.Name, SortOrder = x.Order }));

        if (!await db.Categories.AnyAsync(ct))
            db.Categories.AddRange(Named(
                    "Семент ва хокаҳо", "Рангу лак", "Меху мурват", "Сантехника", "Барқ ва равшанӣ",
                    "Чӯбу тахта", "Бом ва профнастил", "Арматура ва оҳан", "Кафел ва фарш", "Дару тиреза",
                    "Гаҷкартон ва профил", "Гармидорӣ", "Асбобу анҷом", "Ширеш ва герметик", "Дигар")
                .Select(x => new Category { Name = x.Name, SortOrder = x.Order }));

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<int>>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole<int>(role)));
    }

    private static async Task SeedAdminAsync(IServiceProvider services)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        if ((await users.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
            return;

        var options = services.GetRequiredService<IOptions<AdminSeedOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.Phone) || string.IsNullOrWhiteSpace(options.Password))
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbInitializer))
                .LogWarning("There is no Admin yet: set AdminSeed:Phone and AdminSeed:Password and restart");
            return;
        }

        var phone = PhoneNumber.Normalize(options.Phone)
            ?? throw new InvalidOperationException("AdminSeed:Phone must look like +992XXXXXXXXX");
        var admin = new AppUser
        {
            UserName = phone,
            PhoneNumber = phone,
            FullName = options.FullName,
            CreatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime
        };
        Check(await users.CreateAsync(admin, options.Password));
        Check(await users.AddToRoleAsync(admin, Roles.Admin));
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Seed failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    private static IEnumerable<(string Name, int Order)> Named(params string[] names) =>
        names.Select((name, index) => (name, index + 1));
}
