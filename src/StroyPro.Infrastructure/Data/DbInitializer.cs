using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StroyPro.Domain.Entities;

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

    private static IEnumerable<(string Name, int Order)> Named(params string[] names) =>
        names.Select((name, index) => (name, index + 1));
}
