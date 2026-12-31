using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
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

    [Fact]
    public async Task Old_purchases_and_expenses_stay_completed_and_the_drawer_of_that_day_is_the_same()
    {
        await using (var db = Open())
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO users (user_name, full_name, is_active, created_at, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
                VALUES ('u', 'U', TRUE, now(), FALSE, FALSE, FALSE, FALSE, 0);
                INSERT INTO expense_categories (name, sort_order, is_active) VALUES ('Роҳкиро', 1, TRUE);
                INSERT INTO purchases (client_id, shop_date, total, paid_total, debt_amount, user_id, created_at)
                VALUES (gen_random_uuid(), '2026-12-30', 700, 700, 0, 1, '2026-12-30 08:00+00');
                INSERT INTO purchase_payments (purchase_id, payment_account_id, amount) VALUES (1, 1, 600), (1, 2, 100);
                INSERT INTO expenses (client_id, expense_category_id, payment_account_id, amount, shop_date, user_id, created_at)
                VALUES (gen_random_uuid(), 1, 1, 50, '2026-12-30', 1, now());
                """);
        await StartAsync();

        await using var after = Open();
        Assert.Equal((DocumentStatus.Completed, DocumentStatus.Completed),
            ((await after.Purchases.SingleAsync()).Status, (await after.Expenses.SingleAsync()).Status));
        Assert.All(await after.PurchasePayments.ToListAsync(), p =>
            Assert.Equal((new DateOnly(2026, 12, 30), new DateTime(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc)), (p.ShopDate, p.CreatedAt)));
        var day = new DateOnly(2026, 12, 30);
        var flow = await new CashCalculator(after).GetFlowAsync(day, day, default);
        Assert.Equal((600m, 50m, -650m), (flow.Purchases, flow.Expenses, flow.Net));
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
