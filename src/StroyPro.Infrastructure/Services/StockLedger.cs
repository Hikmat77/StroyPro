using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

/// <summary>
/// Единственное место, где меняется Product.Quantity: всегда вместе с записью в журнал движений.
/// </summary>
public class StockLedger(AppDbContext db, ICurrentUser currentUser, TimeProvider time)
{
    /// <summary>
    /// Блокирует строки товаров до конца транзакции. Порядок по Id одинаковый у всех операций,
    /// поэтому две продажи одних и тех же товаров не попадут в deadlock, а выполнятся по очереди.
    /// </summary>
    public async Task<Dictionary<int, Product>> LockProductsAsync(IEnumerable<int> productIds, CancellationToken ct)
    {
        var ids = productIds.Distinct().ToArray();
        var products = await db.Products
            .FromSql($"SELECT *, xmin FROM products WHERE id = ANY({ids}) ORDER BY id FOR UPDATE")
            .ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != ids.Length)
            throw BusinessException.NotFound("Мол ёфт нашуд");
        return products;
    }

    public void Move(Product product, StockMovementType type, decimal quantity, decimal unitCost,
        StockRefType refType, int? refId, DateTime createdAt, string? note = null)
    {
        if (!StockRules.HasValidSign(type, quantity) || !StockRules.IsExact(quantity))
            throw new InvalidOperationException($"Invalid stock movement {type} {quantity}");

        product.Quantity += quantity;
        product.UpdatedAt = time.GetUtcNow().UtcDateTime;
        db.StockMovements.Add(new StockMovement
        {
            Product = product,
            Type = type,
            Quantity = quantity,
            UnitCost = unitCost,
            RefType = refType,
            RefId = refId,
            UserId = currentUser.Id,
            Note = note,
            CreatedAt = createdAt
        });
    }
}
