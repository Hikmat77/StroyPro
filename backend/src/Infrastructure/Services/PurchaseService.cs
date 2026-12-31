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

            // Порядок замков везде одинаковый: день → список базара → новые товары → строки товаров
            if (dto.ShoppingTripId is not null)
                await transactions.LockAsync(AppLock.ProductRequest, 0, shared: false, ct);

            var productIds = new List<int>();
            foreach (var item in dto.Items)
                productIds.Add(item.ProductId ?? (await CreateProductAsync(item.NewProduct!, ct)).Id);
            var products = await stock.LockProductsAsync(productIds, ct);

            if (dto.ShoppingTripId is { } tripId)
                await MarkBoughtAsync(tripId, dto.Items, productIds, ct);

            var purchase = new Purchase
            {
                ClientId = dto.ClientId,
                SupplierId = dto.SupplierId,
                ShoppingTripId = dto.ShoppingTripId,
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
                    Amount = p.Amount,
                    ShopDate = shopDate,
                    CreatedAt = createdAt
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

    /// <summary>
    /// Отмена ошибочного прихода. Ничего не удаляется: склад, долг и оплаты получают обратные записи.
    /// Уже проданный товар не мешает отмене (остаток может уйти в минус), уже оплаченный долг становится нашим авансом.
    /// </summary>
    public async Task<GenericResponse<PurchaseDto>> VoidAsync(int id, VoidDocumentDto dto, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var today = ShopClock.ShopDate(now);
        var reason = dto.Reason.Trim();

        var (cashBack, warnings) = await transactions.RunAsync(async () =>
        {
            var head = await db.Purchases.AsNoTracking().Where(p => p.Id == id)
                .Select(p => new { p.ShopDate, p.SupplierId }).FirstOrDefaultAsync(ct) ?? throw NotFound();
            await guard.EnterDaysAsync(ct, head.ShopDate, today);
            if (head.SupplierId is { } supplierId)
                await transactions.LockAsync(AppLock.Supplier, supplierId, shared: false, ct);

            var purchase = await db.Purchases.FromSql($"SELECT * FROM purchases WHERE id = {id} FOR UPDATE").SingleAsync(ct);
            if (purchase.Status == DocumentStatus.Voided)
                throw BusinessException.Conflict("Ин қабул аллакай бекор шудааст");
            var items = await db.PurchaseItems.AsNoTracking().Where(i => i.PurchaseId == id).OrderBy(i => i.Id).ToListAsync(ct);
            var payments = await db.PurchasePayments.AsNoTracking().Include(p => p.PaymentAccount)
                .Where(p => p.PurchaseId == id).OrderBy(p => p.Id).ToListAsync(ct);

            var products = await stock.LockProductsAsync(items.Select(i => i.ProductId), ct);
            var costs = await RecalculateCostsAsync(id, products, ct);
            foreach (var item in items)
                stock.Move(products[item.ProductId], StockMovementType.PurchaseVoid, -item.Quantity, item.UnitCost,
                    StockRefType.Purchase, id, now, reason);

            // Деньги возвращаются туда, откуда ушли: в кассу — только если платили из кассы
            db.PurchasePayments.AddRange(payments.Select(p => new PurchasePayment
            {
                PurchaseId = id,
                PaymentAccountId = p.PaymentAccountId,
                Amount = -p.Amount,
                ShopDate = today,
                CreatedAt = now
            }));

            var notes = products.Values.Where(p => StockRules.IsNegative(p.Quantity)).OrderBy(p => p.Id)
                .Select(p => $"{p.Name}: бақия дар анбор манфӣ шуд ({p.Quantity:0.###})").ToList();
            if (purchase.DebtAmount > 0)
            {
                db.SupplierLedger.Add(new SupplierLedgerEntry
                {
                    SupplierId = purchase.SupplierId!.Value,
                    Type = SupplierLedgerType.DebtVoid,
                    Amount = -purchase.DebtAmount,
                    PurchaseId = id,
                    Note = reason,
                    UserId = currentUser.Id,
                    ShopDate = today,
                    CreatedAt = now
                });
                var balance = await db.SupplierLedger.Where(e => e.SupplierId == purchase.SupplierId).SumAsync(e => e.Amount, ct)
                    - purchase.DebtAmount;
                if (balance < 0)
                    notes.Add($"Ин қарз пештар пардохт шуда буд: акнун таъминкунанда аз мо {Money.Format(-balance)} сомонӣ қарздор аст");
            }

            purchase.Status = DocumentStatus.Voided;
            purchase.VoidReason = reason;
            purchase.VoidedById = currentUser.Id;
            purchase.VoidedAt = now;
            audit.Add("Void", nameof(Purchase), id,
                new { Status = DocumentStatus.Completed, purchase.Total, purchase.PaidTotal, purchase.DebtAmount },
                new { purchase.Status, purchase.VoidReason, Costs = costs });
            return (payments.Where(p => p.PaymentAccount.IsCash).Sum(p => p.Amount), notes);
        }, ct);

        return GenericResponse<PurchaseDto>.Ok(await FindDtoAsync(id, ct) with { Warnings = warnings },
            cashBack > 0 ? $"Қабул бекор шуд. Ба касса баргашт: {Money.Format(cashBack)} сомонӣ" : "Қабул бекор шуд");
    }

    /// <summary>
    /// Себестоимость, как будто этого прихода не было (см. AverageCost.Replay). Id движений идут в порядке записи,
    /// потому что каждая операция держит замок строки товара. Если другой цены в истории нет, оставляем последнюю
    /// известную: ноль показал бы ложную прибыль.
    /// </summary>
    private async Task<List<object>> RecalculateCostsAsync(int purchaseId, Dictionary<int, Product> products, CancellationToken ct)
    {
        var ids = products.Keys.ToArray();
        var removed = db.Purchases.Where(p => p.Id == purchaseId || p.Status == DocumentStatus.Voided).Select(p => (int?)p.Id);
        var history = await db.StockMovements.AsNoTracking()
            .Where(m => ids.Contains(m.ProductId) && !(m.RefType == StockRefType.Purchase && removed.Contains(m.RefId)))
            .OrderBy(m => m.Id)
            .Select(m => new { m.ProductId, Movement = new CostMovement(m.Type, m.Quantity, m.UnitCost) })
            .ToListAsync(ct);
        var byProduct = history.ToLookup(m => m.ProductId, m => m.Movement);

        var changes = new List<object>();
        foreach (var product in products.Values.OrderBy(p => p.Id))
        {
            var old = product.AverageCost;
            product.AverageCost = AverageCost.Replay(byProduct[product.Id]) ?? old;
            if (product.AverageCost != old)
                changes.Add(new { ProductId = product.Id, Old = old, New = product.AverageCost });
        }
        return changes;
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
        if (filter.Status is { } status)
            query = query.Where(p => p.Status == status);
        if (filter.SupplierId is { } supplierId)
            query = query.Where(p => p.SupplierId == supplierId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<PurchaseListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<PurchaseListItemDto>.Ok(items, total, filter);
    }

    /// <summary>Отмечает в списке для базара то, что пришло, и закрывает просьбы покупателей.</summary>
    private async Task MarkBoughtAsync(int tripId, IReadOnlyList<PurchaseItemInputDto> items, List<int> productIds, CancellationToken ct)
    {
        var trip = await db.ShoppingTrips.Include(t => t.Items).ThenInclude(i => i.ProductRequest)
            .FirstOrDefaultAsync(t => t.Id == tripId, ct) ?? throw BusinessException.NotFound("Рӯйхати бозор ёфт нашуд");

        // Галочки, которые ака поставил на базаре, — это план; настоящее количество берём из прихода
        var received = new Dictionary<int, decimal>();
        for (var index = 0; index < items.Count; index++)
        {
            var productId = productIds[index];
            var line = items[index].TripItemId is { } lineId
                ? trip.Items.Find(i => i.Id == lineId) ?? throw BusinessException.NotFound("Ин сатр дар рӯйхати бозор нест")
                : trip.Items.Find(i => i.ProductId == productId);
            if (line is null)
                continue;

            received[line.Id] = received.GetValueOrDefault(line.Id) + items[index].Quantity;
            line.IsBought = true;
            line.BoughtQuantity = received[line.Id];
            line.ProductId ??= productId;
            if (line.ProductRequest is { } request)
            {
                request.Status = ProductRequestStatus.Bought;
                request.ProductId ??= productId;
            }
        }
        if (trip.Status == ShoppingTripStatus.Draft)
            trip.Status = ShoppingTripStatus.InProgress;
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
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Қабули мол ёфт нашуд");
}
