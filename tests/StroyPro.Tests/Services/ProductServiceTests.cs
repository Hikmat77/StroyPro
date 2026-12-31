using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class ProductServiceTests : ShopTest
{
    private static CreateProductDto New(string name, decimal price = 100, decimal min = 90, string? code = null,
        decimal quantity = 0, decimal cost = 0) => new(code, name, 1, Unit.Piece, price, min, 0, false, quantity, cost);

    private async Task<ProductDto> Create(CreateProductDto dto) =>
        (await Call((IProductService s) => s.CreateAsync(dto, default))).Data!;

    private static UpdateProductDto Edit(ProductDto p) =>
        new(p.Code, p.Name, p.CategoryId, p.Unit, p.SalePrice, p.MinPrice, p.MinStock, p.IsFavorite, p.IsActive);

    private Task<GenericResponse<ProductDto>> Update(int id, UpdateProductDto dto) =>
        Call((IProductService s) => s.UpdateAsync(id, dto, default));

    private async Task<string[]> Search(string q) =>
        (await Call((IProductService s) => s.GetListAsync(new ProductFilter { Q = q }, default))).Data!.Select(p => p.Name).ToArray();

    private async Task<CatalogDto> Catalog(DateTime? since = null) =>
        (await Call((IProductService s) => s.GetCatalogAsync(since, default))).Data!;

    [Fact]
    public async Task Opening_stock_is_written_as_a_movement()
    {
        var product = await Create(New("Семент М400", quantity: 25.5m, cost: 61.20m));
        Assert.Equal((25.5m, 61.20m), (product.Quantity, product.AverageCost));
        var movement = await Query(db => db.StockMovements.SingleAsync());
        Assert.Equal((StockMovementType.Opening, 25.5m, 61.20m), (movement.Type, movement.Quantity, movement.UnitCost));
    }

    [Fact]
    public async Task Code_is_generated_and_skips_a_taken_one()
    {
        await Create(New("А", code: "c-002"));
        Assert.Equal("C-001", (await Create(New("Б"))).Code);
        Assert.Equal("C-003", (await Create(New("В"))).Code);
        await Fails(409, () => Create(New("Г", code: "C-002")));
    }

    [Fact]
    public async Task Same_name_is_rejected_even_when_sent_at_the_same_time()
    {
        var attempts = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            try { await Create(New("Рахи  Пластикӣ")); return true; }
            catch (BusinessException e) when (e.StatusCode == 409) { return false; }
        }));
        Assert.Single(attempts, created => created);
        await Fails(409, () => Create(New("рахи пластики")));
    }

    [Theory]
    [InlineData(100, 101, 0)]      // минимальная выше обычной
    [InlineData(0, 0, 0)]
    [InlineData(-5, -6, 0)]
    [InlineData(10.555, 5, 0)]     // доли дирама
    [InlineData(10, 5, 1.0005)]    // доли грамма
    public async Task Wrong_numbers_are_rejected(decimal price, decimal min, decimal quantity) =>
        await Fails(400, () => Create(New("Мол", price, min, quantity: quantity)));

    [Fact]
    public async Task Search_finds_by_code_and_words_in_any_order_without_tajik_letters()
    {
        await Create(New("Краскаи ҷигарӣ 5 кг", code: "K-77"));
        await Create(New("Краскаи сафед 5 кг"));
        Assert.Equal(["Краскаи ҷигарӣ 5 кг"], await Search("чигари краска"));
        Assert.Equal(["Краскаи ҷигарӣ 5 кг"], await Search("k-77"));
        Assert.Equal(2, (await Search("5 кг")).Length);
        Assert.Empty(await Search("%")); // спецсимволы LIKE — обычный текст
    }

    [Fact]
    public async Task Price_change_is_recorded_in_history_and_audit()
    {
        var product = await Create(New("Семент"));
        await Update(product.Id, Edit(product) with { MinStock = 5 });
        Assert.Equal(0, await Query(db => db.PriceHistory.CountAsync()));

        await Update(product.Id, Edit(product) with { SalePrice = 110, MinPrice = 95 });
        var history = (await Call((IProductService s) => s.GetPriceHistoryAsync(product.Id, new PagedQuery(), default))).Data!.Single();
        Assert.Equal((100m, 110m, 90m, 95m, "Admin"),
            (history.OldSalePrice, history.NewSalePrice, history.OldMinPrice, history.NewMinPrice, history.ChangedByName));
        var audit = await Query(db => db.AuditLogs.OrderBy(a => a.Id).LastAsync());
        Assert.Contains("\"salePrice\": 100", audit.OldValues);
        Assert.Contains("\"salePrice\": 110", audit.NewValues);
    }

    [Fact]
    public async Task Unit_cannot_change_after_the_first_movement()
    {
        var empty = await Create(New("Сим"));
        Assert.Equal(Unit.Meter, (await Update(empty.Id, Edit(empty) with { Unit = Unit.Meter })).Data!.Unit);

        var used = await Create(New("Мех", quantity: 5));
        await Fails(409, () => Update(used.Id, Edit(used) with { Unit = Unit.Kg }));
    }

    [Fact]
    public async Task Seller_never_receives_the_purchase_price()
    {
        var product = await Create(New("Семент", quantity: 1, cost: 61));
        User.Become(Roles.Seller);
        Assert.Null((await Call((IProductService s) => s.GetAsync(product.Id, default))).Data!.AverageCost);
        Assert.Null((await Call((IProductService s) => s.GetListAsync(new ProductFilter(), default))).Data!.Single().AverageCost);
        User.Become(Roles.Manager);
        Assert.Equal(61m, (await Call((IProductService s) => s.GetAsync(product.Id, default))).Data!.AverageCost);
    }

    [Fact]
    public async Task Catalog_returns_only_changes_since_last_time_including_disabled()
    {
        var a = await Create(New("А"));
        var b = await Create(New("Б"));
        Clock.UtcNow = Clock.UtcNow.AddHours(1);
        var full = await Catalog();
        Assert.True(full.IsFull);
        Assert.Equal(2, full.Items.Count);

        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);
        Assert.Empty((await Catalog(full.ServerTime)).Items);

        await Update(b.Id, Edit(b) with { IsActive = false });
        var changes = await Catalog(full.ServerTime);
        Assert.False(changes.IsFull);
        Assert.Equal((b.Id, false), (changes.Items.Single().Id, changes.Items.Single().IsActive));
        Assert.Equal([a.Id], (await Catalog()).Items.Select(p => p.Id));
    }

    [Fact]
    public async Task Catalog_is_cached_until_a_product_changes()
    {
        var product = await Create(New("А"));
        await Catalog();
        await Sql("UPDATE products SET sale_price = 777"); // мимо сервиса: кэш об этом не знает
        Assert.Equal(100m, (await Catalog()).Items.Single().SalePrice);

        await Call((IProductService s) => s.SetFavoriteAsync(product.Id, new SetFavoriteDto(true), default));
        Assert.Equal((777m, true), ((await Catalog()).Items.Single().SalePrice, (await Catalog()).Items.Single().IsFavorite));
    }

    [Fact]
    public async Task Parallel_edits_do_not_lose_each_other()
    {
        var product = await Create(New("А"));
        await Task.WhenAll(Enumerable.Range(1, 8).Select(i => Update(product.Id, Edit(product) with { SalePrice = 100 + i })));
        var history = await Query(db => db.PriceHistory.OrderBy(h => h.Id).ToListAsync());
        Assert.Equal(8, history.Count);
        // Каждая следующая запись начинается с цены предыдущей
        Assert.Equal(history.Take(7).Select(h => h.NewSalePrice), history.Skip(1).Select(h => h.OldSalePrice));
    }
}
