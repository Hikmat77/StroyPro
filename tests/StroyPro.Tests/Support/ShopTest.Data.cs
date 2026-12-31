using Microsoft.EntityFrameworkCore;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;

namespace StroyPro.Tests.Support;

/// <summary>Короткие помощники для подготовки данных через настоящие сервисы.</summary>
public abstract partial class ShopTest
{
    /// <summary>Порядок из seed: Нақд, Alif, DC, Дигар.</summary>
    protected const int Cash = 1, Alif = 2;

    protected async Task<int> NewProduct(string name = "Семент", decimal price = 100, decimal min = 90,
        decimal quantity = 100, decimal cost = 60, Unit unit = Unit.Bag, decimal minStock = 0) =>
        await AsAdmin(async () => (await Call((IProductService s) => s.CreateAsync(
            new CreateProductDto(null, name, 1, unit, price, min, minStock, false, quantity, cost), default))).Data!.Id);

    protected async Task<int> NewSupplier(string name = "Корвон") =>
        await AsAdmin(async () => (await Call((ISupplierService s) => s.CreateAsync(new SaveSupplierDto(name), default))).Data!.Id);

    protected Task<Product> Product(int id) => Query(db => db.Products.AsNoTracking().SingleAsync(p => p.Id == id));

    protected async Task AssertStockIsConsistent()
    {
        var result = (await Call((IStockService s) => s.VerifyAsync(default))).Data!;
        Assert.True(result.IsOk, string.Join("; ", result.Mismatches));
    }

    protected async Task<T> AsAdmin<T>(Func<Task<T>> action)
    {
        var role = User.Role!;
        User.Become(Roles.Admin);
        try { return await action(); }
        finally { User.Become(role); }
    }
}
