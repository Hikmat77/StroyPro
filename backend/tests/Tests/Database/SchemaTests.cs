using Microsoft.EntityFrameworkCore;
using Npgsql;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Tests.Support;

namespace Tests.Database;

public class SchemaTests : IAsyncLifetime
{
    private string _database = "";
    private int _userId, _productId, _accountId;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        await using var db = Open();
        var user = new AppUser { UserName = "u", FullName = "U", CreatedAt = DateTime.UtcNow };
        var product = new Product
        {
            Code = "T-1", Name = "Семент", SearchName = "семент", CategoryId = (await db.Categories.FirstAsync()).Id,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(user, product);
        await db.SaveChangesAsync();
        (_userId, _productId) = (user.Id, product.Id);
        _accountId = (await db.PaymentAccounts.SingleAsync(a => a.IsCash)).Id;
    }

    public Task DisposeAsync() => TestDatabase.DropAsync(_database);

    private AppDbContext Open() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(TestDatabase.ConnectionFor(_database)).Options);

    private Sale NewSale(decimal total, decimal paid, decimal debt, int number = 1) => new()
    {
        ClientId = Guid.NewGuid(), Number = number, ShopDate = new DateOnly(2027, 1, 4), SellerId = _userId,
        Subtotal = total, Total = total, PaidTotal = paid, DebtAmount = debt,
        CreatedAt = DateTime.UtcNow, SyncedAt = DateTime.UtcNow
    };

    private async Task<string?> ViolatedConstraintAsync(params object[] entities)
    {
        await using var db = Open();
        db.AddRange(entities);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        return Assert.IsType<PostgresException>(error.InnerException).ConstraintName;
    }

    [Fact]
    public async Task Model_and_migrations_are_in_sync()
    {
        await using var db = Open();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public void Every_dto_field_has_a_source()
    {
        var config = new AutoMapper.MapperConfiguration(c => c.AddMaps(typeof(AppDbContext).Assembly),
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        config.AssertConfigurationIsValid();
        config.CompileMappings();
    }

    [Fact]
    public async Task Reference_data_is_seeded()
    {
        await using var db = Open();
        Assert.Equal(["Нақд", "Alif", "DC", "Дигар", "Пули ака"],
            await db.PaymentAccounts.OrderBy(a => a.SortOrder).Select(a => a.Name).ToListAsync());
        Assert.Equal(5, await db.ExpenseCategories.CountAsync());
        Assert.NotEmpty(await db.Categories.ToListAsync());
    }

    [Fact]
    public async Task Every_money_and_quantity_column_is_exact_numeric()
    {
        await using var db = Open();
        var wrong = await db.Database.SqlQuery<string>($"""
            SELECT table_name || '.' || column_name || ' ' || data_type AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND (data_type IN ('double precision', 'real', 'money')
               OR (data_type = 'numeric' AND (numeric_precision <> 14 OR numeric_scale <>
                   CASE WHEN column_name IN ('quantity', 'min_stock', 'suggested_quantity', 'bought_quantity') THEN 3
                        WHEN table_name || '.' || column_name IN ('products.average_cost', 'sale_items.cost_price', 'stock_movements.unit_cost') THEN 4
                        ELSE 2 END))
               OR data_type = 'timestamp without time zone')
            """).ToListAsync();
        Assert.Empty(wrong);
    }

    [Fact]
    public async Task Database_rejects_sale_where_money_does_not_add_up() =>
        Assert.Equal("ck_sales_total", await ViolatedConstraintAsync(NewSale(100, 60, 0)));

    [Fact]
    public async Task Database_rejects_debt_without_customer() =>
        Assert.Equal("ck_sales_debt_customer", await ViolatedConstraintAsync(NewSale(100, 60, 40)));

    [Fact]
    public async Task Database_rejects_same_client_id_twice()
    {
        var (first, second) = (NewSale(1, 1, 0), NewSale(1, 1, 0, number: 2));
        second.ClientId = first.ClientId;
        Assert.Equal("ix_sales_client_id", await ViolatedConstraintAsync(first, second));
    }

    [Fact]
    public async Task Database_rejects_same_number_in_one_day() =>
        Assert.Equal("ix_sales_shop_date_number", await ViolatedConstraintAsync(NewSale(1, 1, 0), NewSale(1, 1, 0)));

    [Fact]
    public async Task Product_changed_by_someone_else_is_a_concurrency_conflict()
    {
        await using var first = Open();
        await using var second = Open();
        (await first.Products.SingleAsync(p => p.Id == _productId)).Quantity = 5;
        (await second.Products.SingleAsync(p => p.Id == _productId)).Quantity = 7;
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task History_can_be_neither_changed_nor_deleted()
    {
        await using var db = Open();
        var movement = new StockMovement
        {
            ProductId = _productId, Type = StockMovementType.Opening, Quantity = 1, UserId = _userId, CreatedAt = DateTime.UtcNow
        };
        var sale = NewSale(10, 10, 0);
        sale.Payments.Add(new SalePayment { PaymentAccountId = _accountId, Amount = 10, ShopDate = sale.ShopDate, CreatedAt = sale.CreatedAt });
        db.AddRange(movement, sale);
        await db.SaveChangesAsync();

        movement.Quantity = 2;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(movement).State = EntityState.Unchanged;

        db.Remove(sale.Payments[0]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        db.Remove(await db.Sales.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
