using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Rules;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Infrastructure.Data;

namespace Infrastructure.Services;

public class ProductService(
    AppDbContext db,
    IMapper mapper,
    VersionedCache cache,
    TransactionRunner transactions,
    ProductFactory factory,
    StockLedger stock,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : IProductService
{
    /// <summary>
    /// Запас для since: продажа, которая записывалась в момент запроса, попадёт в следующее обновление.
    /// Лишний повтор строки на устройстве безвреден, пропуск — нет.
    /// </summary>
    private static readonly TimeSpan SinceOverlap = TimeSpan.FromMinutes(1);

    public async Task<PagedResponse<ProductListItemDto>> GetListAsync(ProductFilter filter, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking();
        if (filter.IsActive is { } active)
            query = query.Where(p => p.IsActive == active);
        if (filter.CategoryId is { } categoryId)
            query = query.Where(p => p.CategoryId == categoryId);
        if (filter.IsFavorite is { } favorite)
            query = query.Where(p => p.IsFavorite == favorite);
        if (filter.Stock == StockFilter.Low)
            query = query.Where(p => p.Quantity <= p.MinStock);
        if (filter.Stock == StockFilter.Negative)
            query = query.Where(p => p.Quantity < 0);
        foreach (var word in SearchText.Words(filter.Q))
            query = query.Where(p => p.SearchName.Contains(word) || p.Code.ToLower().Contains(word));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<ProductListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        if (!currentUser.CanSeeCost)
            items = items.ConvertAll(p => p with { AverageCost = null });
        return PagedResponse<ProductListItemDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<ProductDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<ProductDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<GenericResponse<CatalogDto>> GetCatalogAsync(DateTimeOffset? since, CancellationToken ct)
    {
        var serverTime = time.GetUtcNow().UtcDateTime - SinceOverlap;
        var all = await cache.GetAsync(VersionedCache.Catalog, () => db.Products.AsNoTracking()
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .ProjectTo<CatalogItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct));
        var items = since is { } from
            ? all.Where(p => p.UpdatedAt >= from.UtcDateTime).ToList()
            : all.Where(p => p.IsActive).ToList();
        return GenericResponse<CatalogDto>.Ok(new CatalogDto(serverTime, since is null, items));
    }

    public async Task<GenericResponse<ProductDto>> CreateAsync(CreateProductDto dto, CancellationToken ct)
    {
        Check.QuantityOrZero(dto.OpeningQuantity, "Бақияи аввала");
        Check.Money(dto.OpeningCost, "Нархи харид");

        var id = await transactions.RunAsync(async () =>
        {
            var product = await factory.CreateAsync(dto, ct);
            product.AverageCost = dto.OpeningCost;
            if (dto.OpeningQuantity > 0)
                stock.Move(product, StockMovementType.Opening, dto.OpeningQuantity, dto.OpeningCost,
                    StockRefType.Product, product.Id, product.CreatedAt, "Бақияи аввала");
            else if (dto.OpeningCost > 0)
                stock.Move(product, StockMovementType.CostChange, 0, dto.OpeningCost,
                    StockRefType.Product, product.Id, product.CreatedAt, "Нархи харид");
            return product.Id;
        }, ct);
        return GenericResponse<ProductDto>.Ok(await FindDtoAsync(id, ct), "Мол илова шуд", 201);
    }

    public async Task<GenericResponse<ProductDto>> UpdateAsync(int id, UpdateProductDto dto, CancellationToken ct)
    {
        Check.Prices(dto.SalePrice, dto.MinPrice);
        Check.QuantityOrZero(dto.MinStock, "Захираи ҳадди ақал");
        if (!Enum.IsDefined(dto.Unit))
            throw new BusinessException("Воҳиди ченак нодуруст аст");

        await transactions.RunAsync(async () =>
        {
            await transactions.LockAsync(AppLock.ProductCreate, 0, shared: false, ct);
            var product = (await stock.LockProductsAsync([id], ct))[id];
            var code = ProductFactory.NormalizeCode(dto.Code);
            await factory.EnsureCategoryAsync(dto.CategoryId, ct);
            await factory.EnsureUniqueCodeAsync(code, id, ct);
            if (dto.IsActive)
                await factory.EnsureUniqueNameAsync(dto.Name, id, ct);

            // 5 мешков не превращаются в 5 кг: единица меняется только пока движений нет
            if (dto.Unit != product.Unit && await db.StockMovements.AnyAsync(m => m.ProductId == id, ct))
                throw BusinessException.Conflict("Воҳиди ченакро иваз кардан мумкин нест: бо ин мол амалиёт шудааст");

            var now = time.GetUtcNow().UtcDateTime;
            if (product.SalePrice != dto.SalePrice || product.MinPrice != dto.MinPrice)
                db.PriceHistory.Add(new PriceHistory
                {
                    ProductId = id,
                    OldSalePrice = product.SalePrice,
                    NewSalePrice = dto.SalePrice,
                    OldMinPrice = product.MinPrice,
                    NewMinPrice = dto.MinPrice,
                    ChangedById = currentUser.Id,
                    ChangedAt = now
                });

            var old = Snapshot(product);
            product.Code = code;
            product.Name = dto.Name.Trim();
            product.SearchName = SearchText.Normalize(dto.Name);
            product.CategoryId = dto.CategoryId;
            product.Unit = dto.Unit;
            product.SalePrice = dto.SalePrice;
            product.MinPrice = dto.MinPrice;
            product.MinStock = dto.MinStock;
            product.IsFavorite = dto.IsFavorite;
            product.IsActive = dto.IsActive;
            product.UpdatedAt = now;
            audit.Add("Update", nameof(Product), id, old, Snapshot(product));
            return true;
        }, ct);
        return GenericResponse<ProductDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    public async Task<GenericResponse<ProductDto>> SetFavoriteAsync(int id, SetFavoriteDto dto, CancellationToken ct)
    {
        await transactions.RunAsync(async () =>
        {
            var product = (await stock.LockProductsAsync([id], ct))[id];
            product.IsFavorite = dto.IsFavorite;
            product.UpdatedAt = time.GetUtcNow().UtcDateTime;
            return true;
        }, ct);
        return GenericResponse<ProductDto>.Ok(await FindDtoAsync(id, ct));
    }

    /// <summary>
    /// Владелец указывает себестоимость, если она неизвестна или неверна. Прошлые продажи не меняются:
    /// их прибыль посчитана по копии цены на момент продажи.
    /// </summary>
    public async Task<GenericResponse<ProductDto>> SetCostAsync(int id, SetCostDto dto, CancellationToken ct)
    {
        Check.Cost(dto.Cost);
        await transactions.RunAsync(async () =>
        {
            var product = (await stock.LockProductsAsync([id], ct))[id];
            var old = product.AverageCost;
            if (old == dto.Cost)
                return true;
            product.AverageCost = dto.Cost;
            stock.Move(product, StockMovementType.CostChange, 0, dto.Cost, StockRefType.Product, id,
                time.GetUtcNow().UtcDateTime, dto.Note?.Trim());
            audit.Add("CostChange", nameof(Product), id, new { AverageCost = old },
                new { AverageCost = dto.Cost, product.Quantity, Note = dto.Note?.Trim() });
            return true;
        }, ct);
        return GenericResponse<ProductDto>.Ok(await FindDtoAsync(id, ct), "Нархи харид сабт шуд");
    }

    public async Task<PagedResponse<PriceHistoryDto>> GetPriceHistoryAsync(int id, PagedQuery page, CancellationToken ct)
    {
        var query = db.PriceHistory.AsNoTracking().Where(h => h.ProductId == id);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Skip((page.PageNumber - 1) * page.PageSize).Take(page.PageSize)
            .ProjectTo<PriceHistoryDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<PriceHistoryDto>.Ok(items, total, page);
    }

    private static object Snapshot(Product p) =>
        new { p.Code, p.Name, p.CategoryId, p.Unit, p.SalePrice, p.MinPrice, p.MinStock, p.IsFavorite, p.IsActive };

    private async Task<ProductDto> FindDtoAsync(int id, CancellationToken ct)
    {
        var dto = await db.Products.AsNoTracking().Where(p => p.Id == id)
            .ProjectTo<ProductDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw BusinessException.NotFound("Мол ёфт нашуд");
        return currentUser.CanSeeCost ? dto : dto with { AverageCost = null };
    }
}
