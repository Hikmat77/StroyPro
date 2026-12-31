using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Infrastructure.Data;
using Tests.Support;

namespace Tests.Database;

/// <summary>Магазин уже работает на первой версии базы: обновление не должно ничего потерять или изменить.</summary>
public class ExistingDatabaseTests : IAsyncLifetime
{
    private string _database = "";

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateEmptyAsync();
        await using var db = Open();
        await db.GetService<IMigrator>().MigrateAsync("Initial");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO payment_accounts (name, is_cash, is_active, sort_order) VALUES
                ('Нақд', TRUE, TRUE, 1), ('Alif', FALSE, TRUE, 2), ('DC', FALSE, TRUE, 3), ('Дигар', FALSE, FALSE, 4)
            """);
    }

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AppDbContext Open() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionFor(_database)).Options);

    /// <summary>То же самое, что делает API при старте.</summary>
    private async Task StartAsync()
    {
        await using var provider = ShopTest.BuildServices(_database, TimeProvider.System, new TestCurrentUser());
        await DbInitializer.InitializeAsync(provider);
    }

    private async Task<List<string>> AccountsAsync()
    {
        await using var db = Open();
        return await db.PaymentAccounts.OrderBy(a => a.Id)
            .Select(a => a.Id + " " + a.Name + (a.IsCash ? " cash" : "") + (a.OutgoingOnly ? " out" : "") + (a.IsActive ? "" : " off")).ToListAsync();
    }

    [Fact]
    public async Task Owner_account_is_added_once_and_old_accounts_stay_the_same()
    {
        await StartAsync();
        await StartAsync();
        Assert.Equal(["1 Нақд cash", "2 Alif", "3 DC", "4 Дигар off", "5 Пули ака out"], await AccountsAsync());

        await using (var db = Open())
            await db.Database.ExecuteSqlRawAsync("UPDATE payment_accounts SET name = 'Пули Акаи калон', is_active = FALSE WHERE id = 5");
        await StartAsync();
        Assert.Equal("5 Пули Акаи калон out off", (await AccountsAsync())[^1]);
    }

    [Theory]
    [InlineData(false, new[] { "5 пули ака out" })]
    [InlineData(true, new[] { "5 пули ака cash", "6 Пули ака (берун аз касса) out" })]
    public async Task Account_with_this_name_made_by_hand_does_not_break_the_start(bool isCash, string[] expected)
    {
        await using (var db = Open())
            await db.Database.ExecuteSqlAsync($"INSERT INTO payment_accounts (name, is_cash, is_active, sort_order) VALUES ('пули ака', {isCash}, TRUE, 5)");
        await StartAsync();
        Assert.Equal(expected, (await AccountsAsync()).Skip(4));
    }
}
