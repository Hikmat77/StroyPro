using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Seed;

/// <summary>
/// Заполняет пустую базу жизнью магазина за последние 60 дней. Продажи, приходы, долги и касса создаются
/// теми же сервисами, что и в работе, только с «машиной времени» вместо часов, поэтому все цифры сходятся.
/// </summary>
public static class DemoSeeder
{
    internal sealed class DemoClock : TimeProvider
    {
        public DateTime UtcNow { get; set; } = DateTime.UtcNow;
        public override DateTimeOffset GetUtcNow() => new(UtcNow);
    }

    internal sealed class DemoUser : ICurrentUser
    {
        public int? IdOrNull { get; private set; }
        public string? Role { get; private set; }
        public void Become(AppUser user, string role) => (IdOrNull, Role) = (user.Id, role);
    }

    internal sealed record Staff(AppUser Admin, AppUser Manager, AppUser[] Sellers);

    /// <returns>true, если данные созданы; false, если товары уже есть.</returns>
    public static async Task<bool> SeedAsync(IConfiguration configuration, DateTime utcNow, ILogger logger, CancellationToken ct = default)
    {
        var options = configuration.GetSection(DemoOptions.Section).Get<DemoOptions>() ?? new DemoOptions();
        var clock = new DemoClock { UtcNow = utcNow };
        var currentUser = new DemoUser();
        var services = new ServiceCollection();
        services.AddLogging().AddInfrastructure(configuration);
        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));
        services.AddSingleton<ICurrentUser>(currentUser);
        await using var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope())
            if (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.AnyAsync(ct))
                return false;
        if (string.IsNullOrWhiteSpace(options.DemoPassword) || options.AdminPin is null || options.ManagerPin is null)
            throw new InvalidOperationException("Demo data needs Seed:DemoPassword, Seed:AdminPin and Seed:ManagerPin in local settings");

        logger.LogInformation("Creating demo data for {Days} days, please wait about a minute…", options.Days);
        var today = ShopClock.ShopDate(utcNow);
        var firstDay = today.AddDays(1 - options.Days);
        clock.UtcNow = ShopClock.DayStartUtc(firstDay).AddHours(7);

        var staff = await CreateStaffAsync(provider, options, clock.UtcNow);
        currentUser.Become(staff.Admin, Roles.Admin);
        await CreateProductsAsync(provider, staff.Admin.Id, clock.UtcNow, ct);
        await new DemoShopLife(provider, clock, currentUser, staff).RunAsync(firstDay, today, utcNow, ct);

        clock.UtcNow = utcNow;
        await using (var scope = provider.CreateAsyncScope())
        {
            var maintenance = scope.ServiceProvider.GetRequiredService<IMaintenanceService>();
            await maintenance.BuildDailySummariesAsync(ct);
            await maintenance.NotifyLowStockAsync(ct);
            await maintenance.NotifyDueDebtsAsync(ct);
            var stock = (await scope.ServiceProvider.GetRequiredService<IStockService>().VerifyAsync(ct)).Data!;
            if (!stock.IsOk)
                throw new InvalidOperationException($"Demo data is inconsistent: {stock.Mismatches.Count} stock mismatches");
            logger.LogInformation("Demo data is ready: {Products} products, stock verified", stock.ProductsChecked);
        }
        return true;
    }

    private static async Task<Staff> CreateStaffAsync(IServiceProvider provider, DemoOptions options, DateTime createdAt)
    {
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var admin = (await users.GetUsersInRoleAsync(Roles.Admin)).FirstOrDefault()
            ?? throw new InvalidOperationException("Demo data needs an Admin: set AdminSeed:Phone and AdminSeed:Password");
        admin.PinHash ??= users.PasswordHasher.HashPassword(admin, options.AdminPin!);
        Check(await users.UpdateAsync(admin));

        async Task<AppUser> Create(string phone, string name, string role, string? pin = null)
        {
            var user = new AppUser { UserName = phone, PhoneNumber = phone, FullName = name, CreatedAt = createdAt };
            if (pin is not null)
                user.PinHash = users.PasswordHasher.HashPassword(user, pin);
            Check(await users.CreateAsync(user, options.DemoPassword!));
            Check(await users.AddToRoleAsync(user, role));
            return user;
        }

        return new Staff(admin,
            await Create("+992900000002", "Фаррух (мудир)", Roles.Manager, options.ManagerPin),
            [
                await Create("+992900000003", "Ҷамшед (фурӯшанда)", Roles.Seller),
                await Create("+992900000004", "Мадина (фурӯшанда)", Roles.Seller)
            ]);
    }

    /// <summary>2000 товаров добавляем пачкой: товар и его начальное движение вместе.</summary>
    private static async Task CreateProductsAsync(IServiceProvider provider, int userId, DateTime now, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categories = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id, ct);
        var random = new Random(2027);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var products = DemoCatalog.Build().Select((item, index) =>
        {
            // Дешёвого и ходового много, дорогого — несколько штук; часть товаров закончилась
            var normal = Math.Ceiling(Math.Clamp(1500m * (1 + item.Popularity) / 4 / item.SalePrice, 2, 600));
            var quantity = random.Next(100) < 3 ? 0 : Math.Ceiling(normal * (0.5m + (decimal)random.NextDouble()));
            return new Product
            {
                Code = $"C-{index + 1:D3}",
                Name = item.Name,
                SearchName = SearchText.Normalize(item.Name),
                CategoryId = categories[item.Category],
                Unit = item.Unit,
                SalePrice = item.SalePrice,
                MinPrice = item.MinPrice,
                AverageCost = item.Cost,
                Quantity = quantity,
                MinStock = item.Popularity >= 4 ? Math.Ceiling(normal * 0.15m) : 0,
                IsFavorite = item.Popularity >= 9 || (item.Popularity >= 7 && index % 9 == 0),
                CreatedAt = now,
                UpdatedAt = now
            };
        }).ToList();
        db.Products.AddRange(products);
        db.StockMovements.AddRange(products.Where(p => p.Quantity > 0).Select(p => new StockMovement
        {
            Product = p,
            Type = StockMovementType.Opening,
            Quantity = p.Quantity,
            UnitCost = p.AverageCost,
            RefType = StockRefType.Product,
            UserId = userId,
            Note = "Бақияи аввала",
            CreatedAt = now
        }));
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT setval('product_code_seq', {products.Count})", ct);
        await transaction.CommitAsync(ct);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Demo seed failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
