using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Seed;
using Tests.Support;

namespace Tests.Services;

public class DemoDataTests : IAsyncLifetime
{
    private string _database = "";

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        await using var db = Open();
        // В демо-базе сначала есть только ака
        await db.Database.ExecuteSqlRawAsync("DELETE FROM user_roles WHERE user_id > 1; DELETE FROM users WHERE id > 1");
    }

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AppDbContext Open() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionFor(_database)).Options);

    [Fact]
    public void Catalog_has_about_two_thousand_unique_products_with_sane_prices()
    {
        var products = DemoCatalog.Build();
        Assert.InRange(products.Count, 1900, 2200);
        Assert.Equal(products.Count, products.Select(p => Domain.Rules.SearchText.Normalize(p.Name)).Distinct().Count());
        Assert.All(products, p => Assert.True(p.Cost > 0 && p.Cost <= p.MinPrice && p.MinPrice <= p.SalePrice, p.ToString()));
    }

    [Fact]
    public async Task Ten_days_of_shop_life_reconcile_to_the_diram()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = TestDatabase.ConnectionFor(_database),
            ["Seed:Days"] = "10", ["Seed:DemoPassword"] = TestUsers.Password, ["Seed:AdminPin"] = "1111", ["Seed:ManagerPin"] = "2222"
        }).Build();
        var evening = new DateTime(2027, 1, 4, 11, 0, 0, DateTimeKind.Utc); // 16:00 по Душанбе
        Assert.True(await DemoSeeder.SeedAsync(configuration, evening, NullLogger.Instance));
        Assert.False(await DemoSeeder.SeedAsync(configuration, evening, NullLogger.Instance)); // второй запуск ничего не делает

        await using var db = Open();
        Assert.Empty(await Reconciliation.FindProblemsAsync(db));
        Assert.Equal(4, await db.Users.CountAsync());
        Assert.InRange(await db.Sales.CountAsync(), 120, 320);
        Assert.Equal(9, await db.DayCloses.CountAsync());
        Assert.True(await db.Sales.AnyAsync(s => s.Status == SaleStatus.Voided));
        Assert.True(await db.Purchases.AnyAsync(p => p.Status == DocumentStatus.Completed));
        Assert.True(await db.Purchases.AnyAsync(p => p.Status == DocumentStatus.Voided));
        Assert.True(await db.Expenses.AnyAsync(e => e.Status == DocumentStatus.Voided));
        Assert.False(await db.Sales.AnyAsync(s => s.CreatedAt > evening));
    }

    [Fact]
    public async Task Reconciliation_really_finds_a_broken_number()
    {
        await using var db = Open();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO products (code, name, search_name, category_id, unit, sale_price, min_price, average_cost, quantity, min_stock, is_favorite, is_active, created_at, updated_at)
            VALUES ('X', 'X', 'x', 1, 'Piece', 1, 1, 1, 5, 0, FALSE, TRUE, now(), now())
            """);
        Assert.Equal(["stock = movements: 1"], await Reconciliation.FindProblemsAsync(db));
    }
}
