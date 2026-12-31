using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class PurchaseService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    MoneyGuard guard,
    ProductFactory factory,
    StockLedger stock,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : IPurchaseService
{
    public async Task<GenericResponse<PurchaseDto>> CreateAsync(CreatePurchaseDto dto, CancellationToken ct)
    {
        Validate(dto);
        var payments = dto.Payments ?? [];
        var total = dto.Items.Sum(i => Money.Line(i.Quantity, i.UnitCost));
        var paid = payments.Sum(p => p.Amount);
        if (paid > total)
            throw new BusinessException("Пардохт аз маблағи умумӣ зиёд аст");
        var debt = total - paid;
        if (debt > 0 && dto.SupplierId is null)
            throw new BusinessException("Барои қарз таъминкунандаро интихоб кунед");

        var createdAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, time.GetUtcNow().UtcDateTime);
        var shopDate = ShopClock.ShopDate(createdAt);

        var (id, isNew) = await transactions.RunAsync(async () =>
        {
            var existing = await db.Purchases.Where(p => p.ClientId == dto.ClientId).Select(p => p.Id).FirstOrDefaultAsync(ct);
            if (existing != 0)
                return (existing, false);

            await guard.EnterDaysAsync(ct, shopDate);
            await guard.EnsureAccountsAsync(payments.Select(p => p.PaymentAccountId), ct);
            if (dto.SupplierId is { } supplierId && !await db.Suppliers.AnyAsync(s => s.Id == supplierId, ct))
                throw BusinessException.NotFound("Таъминкунанда ёфт нашуд");

            var productIds = new List<int>();
            foreach (var item in dto.Items)
                productIds.Add(item.ProductId ?? (await CreateProductAsync(item.NewProduct!, ct)).Id);
            var products = await stock.LockProductsAsync(productIds, ct);

            var purchase = new Purchase
            {
                ClientId = dto.ClientId,
                SupplierId = dto.SupplierId,
                ShopDate = shopDate,
                Total = total,
                PaidTotal = paid,
                DebtAmount = debt,
                Note = dto.Note?.Trim(),
                UserId = currentUser.Id,
                CreatedAt = createdAt,
                Items = dto.Items.Select((item, index) => new PurchaseItem
                {
                    ProductId = productIds[index],
                    Quantity = item.Quantity,
                    UnitCost = item.UnitCost,
                    LineTotal = Money.Line(item.Quantity, item.UnitCost)
                }).ToList(),
                Payments = payments.Select(p => new PurchasePayment
                {
                    PaymentAccountId = p.PaymentAccountId,
                    Amount = p.Amount
                }).ToList()
            };
            db.Purchases.Add(purchase);
            await db.SaveChangesAsync(ct); // нужен Id для журналов

            foreach (var item in purchase.Items)
            {
                var product = products[item.ProductId];
                product.AverageCost = AverageCost.AfterPurchase(
                    product.Quantity, product.AverageCost, item.Quantity, item.UnitCost);
                stock.Move(product, StockMovementType.Purchase, item.Quantity, item.UnitCost,
                    StockRefType.Purchase, purchase.Id, createdAt);
            }

            if (debt > 0)
                db.SupplierLedger.Add(new SupplierLedgerEntry
                {
                    SupplierId = dto.SupplierId!.Value,
                    Type = SupplierLedgerType.Debt,
                    Amount = debt,
                    PurchaseId = purchase.Id,
                    DueDate = dto.DebtDueDate,
                    UserId = currentUser.Id,
                    ShopDate = shopDate,
                    CreatedAt = createdAt
                });

            audit.Add("Create", nameof(Purchase), purchase.Id, null,
                new { purchase.SupplierId, purchase.Total, purchase.PaidTotal, purchase.DebtAmount, Items = purchase.Items.Count });
            return (purchase.Id, true);
        }, ct);

        var result = await FindDtoAsync(id, ct);
        return isNew
            ? GenericResponse<PurchaseDto>.Ok(result, "Мол қабул шуд", 201)
            : GenericResponse<PurchaseDto>.Ok(result, "Ин қабул пештар сабт шуда буд");
    }

    public async Task<GenericResponse<PurchaseDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<PurchaseDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<PagedResponse<PurchaseListItemDto>> GetListAsync(PurchaseFilter filter, CancellationToken ct)
    {
        var query = db.Purchases.AsNoTracking();
        if (filter.From is { } from)
            query = query.Where(p => p.ShopDate >= from);
        if (filter.To is { } to)
            query = query.Where(p => p.ShopDate <= to);
        if (filter.SupplierId is { } supplierId)
            query = query.Where(p => p.SupplierId == supplierId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<PurchaseListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<PurchaseListItemDto>.Ok(items, total, filter);
    }

    private static void Validate(CreatePurchaseDto dto)
    {
        Check.ClientId(dto.ClientId);
        if (dto.Items.Count == 0)
            throw new BusinessException("Ҳадди ақал як мол илова кунед");
        foreach (var item in dto.Items)
        {
            if (item.ProductId is null == item.NewProduct is null)
                throw new BusinessException("Барои ҳар сатр молро аз каталог интихоб кунед ё моли нав нависед");
            Check.Quantity(item.Quantity);
            Check.Money(item.UnitCost, "Нархи харид");
        }
        MoneyGuard.CheckAmounts(dto.Payments ?? []);
    }

    private Task<Product> CreateProductAsync(NewProductDto dto, CancellationToken ct) =>
        factory.CreateAsync(new CreateProductDto(dto.Code, dto.Name, dto.CategoryId, dto.Unit, dto.SalePrice,
            dto.MinPrice, dto.MinStock, dto.IsFavorite), ct);

    private async Task<PurchaseDto> FindDtoAsync(int id, CancellationToken ct) =>
        await db.Purchases.AsNoTracking().Where(p => p.Id == id)
            .ProjectTo<PurchaseDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw BusinessException.NotFound("Қабули мол ёфт нашуд");
}
