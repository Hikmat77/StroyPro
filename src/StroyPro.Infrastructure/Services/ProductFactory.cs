using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;
using StroyPro.Infrastructure.Data.Configurations;

namespace StroyPro.Infrastructure.Services;

/// <summary>Создаёт товар внутри открытой транзакции: из каталога или прямо из прихода.</summary>
public class ProductFactory(AppDbContext db, TransactionRunner transactions, AuditWriter audit, TimeProvider time)
{
    public async Task<Product> CreateAsync(CreateProductDto dto, CancellationToken ct)
    {
        Check.Prices(dto.SalePrice, dto.MinPrice);
        Check.QuantityOrZero(dto.MinStock, "Захираи ҳадди ақал");
        if (!Enum.IsDefined(dto.Unit))
            throw new BusinessException("Воҳиди ченак нодуруст аст");
        await EnsureCategoryAsync(dto.CategoryId, ct);

        // Двойное нажатие «сохранить» не создаст два одинаковых товара
        await transactions.LockAsync(AppLock.ProductCreate, 0, shared: false, ct);
        await EnsureUniqueNameAsync(dto.Name, null, ct);

        var now = time.GetUtcNow().UtcDateTime;
        var product = new Product
        {
            Code = await ResolveCodeAsync(dto.Code, ct),
            Name = dto.Name.Trim(),
            SearchName = SearchText.Normalize(dto.Name),
            CategoryId = dto.CategoryId,
            Unit = dto.Unit,
            SalePrice = dto.SalePrice,
            MinPrice = dto.MinPrice,
            MinStock = dto.MinStock,
            IsFavorite = dto.IsFavorite,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        audit.Add("Create", nameof(Product), product.Id, null,
            new { product.Code, product.Name, product.Unit, product.SalePrice, product.MinPrice });
        return product;
    }

    public async Task EnsureCategoryAsync(int categoryId, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            throw new BusinessException("Гурӯҳи мол ёфт нашуд");
    }

    public async Task EnsureUniqueNameAsync(string name, int? exceptId, CancellationToken ct)
    {
        var searchName = SearchText.Normalize(name);
        var code = await db.Products.Where(p => p.SearchName == searchName && p.IsActive && p.Id != exceptId)
            .Select(p => p.Code).FirstOrDefaultAsync(ct);
        if (code is not null)
            throw BusinessException.Conflict($"Моли «{name.Trim()}» аллакай ҳаст (код {code})");
    }

    public async Task EnsureUniqueCodeAsync(string code, int? exceptId, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Code == code && p.Id != exceptId, ct))
            throw BusinessException.Conflict($"Коди {code} аллакай банд аст");
    }

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private async Task<string> ResolveCodeAsync(string? requested, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var code = NormalizeCode(requested);
            await EnsureUniqueCodeAsync(code, null, ct);
            return code;
        }

        while (true)
        {
            var next = (await db.Database
                .SqlQueryRaw<long>($"SELECT nextval('{ProductConfiguration.CodeSequence}') AS \"Value\"")
                .ToListAsync(ct))[0];
            var code = $"C-{next:D3}";
            if (!await db.Products.AnyAsync(p => p.Code == code, ct))
                return code;
        }
    }
}
