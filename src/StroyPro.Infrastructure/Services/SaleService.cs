using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class SaleService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    MoneyGuard guard,
    StockLedger stock,
    IPinService pins,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time,
    ILogger<SaleService> logger) : ISaleService
{
    private sealed record Saved(int Id, bool IsNew, IReadOnlyList<string> Warnings);

    public async Task<GenericResponse<SaleDto>> CreateAsync(CreateSaleDto dto, CancellationToken ct)
    {
        Check.ClientId(dto.ClientId);
        var debt = dto.Debt?.Amount ?? 0;
        if (debt > 0 && dto.CustomerId is null)
            throw new BusinessException("Барои қарз муштариро интихоб кунед");

        var now = time.GetUtcNow().UtcDateTime;
        var createdAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, now);
        var saved = await transactions.RunAsync(() => SaveAsync(dto, debt, createdAt, now, ct), ct);

        var sale = await FindDtoAsync(saved.Id, ct) with { Warnings = saved.Warnings };
        if (!saved.IsNew)
            return GenericResponse<SaleDto>.Ok(sale, "Ин фурӯш пештар сабт шуда буд");
        logger.LogInformation("Sale {SaleId} saved: total {Total}, debt {Debt}, seller {SellerId}",
            sale.Id, sale.Total, sale.DebtAmount, sale.SellerId);
        return GenericResponse<SaleDto>.Ok(sale, $"Фурӯши №{sale.Number} сабт шуд", 201);
    }

    /// <summary>Всё внутри одной транзакции: продажа, строки, склад, оплаты и долг клиента.</summary>
    private async Task<Saved> SaveAsync(CreateSaleDto dto, decimal debt, DateTime createdAt, DateTime now, CancellationToken ct)
    {
        var existing = await db.Sales.Where(s => s.ClientId == dto.ClientId).Select(s => s.Id).FirstOrDefaultAsync(ct);
        if (existing != 0)
            return new Saved(existing, false, []);

        var payments = dto.Payments ?? [];
        var shopDate = ShopClock.ShopDate(createdAt);
        await guard.EnterDaysAsync(ct, shopDate);
        await guard.EnsureAccountsAsync(payments.Select(p => p.PaymentAccountId), ct);
        if (dto.CustomerId is { } customerId && !await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw BusinessException.NotFound("Муштарӣ ёфт нашуд");

        var products = await stock.LockProductsAsync(dto.Items.Select(i => i.ProductId), ct);
        var totals = SaleCalculator.Calculate(
            dto.Items.Select(i => new SaleLine(i.Quantity, i.UnitPrice, products[i.ProductId].SalePrice, products[i.ProductId].MinPrice)).ToList(),
            dto.Discount, payments.Select(p => p.Amount).ToList(), debt);

        var sale = new Sale
        {
            ClientId = dto.ClientId,
            Number = await NextNumberAsync(shopDate, ct),
            ShopDate = shopDate,
            CustomerId = dto.CustomerId,
            SellerId = currentUser.Id,
            Subtotal = totals.Subtotal,
            Discount = dto.Discount,
            Total = totals.Total,
            PaidTotal = totals.PaidTotal,
            DebtAmount = totals.DebtAmount,
            Status = SaleStatus.Completed,
            ApprovedById = totals.NeedsApproval ? await ApproveAsync(dto.ApproverPin, ct) : null,
            CreatedAt = createdAt,
            SyncedAt = now,
            Items = dto.Items.Select(i => NewItem(i, products[i.ProductId])).ToList(),
            Payments = payments.Select(p => new SalePayment
            {
                PaymentAccountId = p.PaymentAccountId,
                Amount = p.Amount,
                ShopDate = shopDate,
                CreatedAt = createdAt
            }).ToList()
        };
        db.Sales.Add(sale);
        await db.SaveChangesAsync(ct); // нужен Id для журналов

        foreach (var item in sale.Items)
            stock.Move(products[item.ProductId], StockMovementType.Sale, -item.Quantity, item.CostPrice,
                StockRefType.Sale, sale.Id, createdAt);

        if (debt > 0)
            db.CustomerLedger.Add(new CustomerLedgerEntry
            {
                CustomerId = dto.CustomerId!.Value,
                Type = CustomerLedgerType.Debt,
                Amount = debt,
                SaleId = sale.Id,
                DueDate = dto.Debt!.DueDate,
                UserId = currentUser.Id,
                ShopDate = shopDate,
                CreatedAt = createdAt
            });

        audit.Add("Create", nameof(Sale), sale.Id, null, new
        {
            sale.Number, sale.ShopDate, sale.Subtotal, sale.Discount, sale.Total, sale.PaidTotal, sale.DebtAmount,
            sale.CustomerId, sale.ApprovedById
        });

        var warnings = products.Values.Where(p => StockRules.IsNegative(p.Quantity))
            .Select(p => $"{p.Name}: бақия дар анбор манфӣ шуд ({p.Quantity:0.###})").ToList();
        return new Saved(sale.Id, true, warnings);
    }

    public async Task<GenericResponse<SaleDto>> VoidAsync(int id, VoidSaleDto dto, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var today = ShopClock.ShopDate(now);

        await transactions.RunAsync(async () =>
        {
            var head = await db.Sales.AsNoTracking().Where(s => s.Id == id)
                .Select(s => new { s.ShopDate, s.CustomerId }).FirstOrDefaultAsync(ct) ?? throw NotFound();
            // Продажа уходит из своего дня, а деньги возвращаются из сегодняшней кассы
            await guard.EnterDaysAsync(ct, head.ShopDate, today);
            if (head.CustomerId is { } customerId)
                await transactions.LockAsync(AppLock.Customer, customerId, shared: false, ct);

            var sale = await db.Sales.FromSql($"SELECT * FROM sales WHERE id = {id} FOR UPDATE").SingleAsync(ct);
            if (sale.Status == SaleStatus.Voided)
                throw BusinessException.Conflict("Ин фурӯш аллакай бекор шудааст");
            var items = await db.SaleItems.AsNoTracking().Where(i => i.SaleId == id).OrderBy(i => i.Id).ToListAsync(ct);
            var payments = await db.SalePayments.AsNoTracking().Where(p => p.SaleId == id).OrderBy(p => p.Id).ToListAsync(ct);

            var products = await stock.LockProductsAsync(items.Select(i => i.ProductId), ct);
            foreach (var item in items)
                stock.Move(products[item.ProductId], StockMovementType.SaleVoid, item.Quantity, item.CostPrice,
                    StockRefType.Sale, id, now, dto.Reason.Trim());

            db.SalePayments.AddRange(payments.Select(p => new SalePayment
            {
                SaleId = id,
                PaymentAccountId = p.PaymentAccountId,
                Amount = -p.Amount,
                ShopDate = today,
                CreatedAt = now
            }));

            if (sale.DebtAmount > 0)
                db.CustomerLedger.Add(new CustomerLedgerEntry
                {
                    CustomerId = sale.CustomerId!.Value,
                    Type = CustomerLedgerType.DebtVoid,
                    Amount = -sale.DebtAmount,
                    SaleId = id,
                    Note = dto.Reason.Trim(),
                    UserId = currentUser.Id,
                    ShopDate = today,
                    CreatedAt = now
                });

            sale.Status = SaleStatus.Voided;
            sale.VoidReason = dto.Reason.Trim();
            sale.VoidedById = currentUser.Id;
            sale.VoidedAt = now;
            audit.Add("Void", nameof(Sale), id, new { Status = SaleStatus.Completed, sale.Total, sale.PaidTotal, sale.DebtAmount },
                new { sale.Status, sale.VoidReason });
            return true;
        }, ct);

        logger.LogInformation("Sale {SaleId} voided by user {UserId}", id, currentUser.Id);
        return GenericResponse<SaleDto>.Ok(await FindDtoAsync(id, ct), "Фурӯш бекор шуд");
    }

    public async Task<GenericResponse<SaleDto>> GetAsync(int id, CancellationToken ct)
    {
        var sale = await FindDtoAsync(id, ct);
        if (!currentUser.IsManagerOrAdmin && sale.SellerId != currentUser.Id)
            throw BusinessException.Forbidden("Шумо танҳо фурӯшҳои худро дида метавонед");
        return GenericResponse<SaleDto>.Ok(sale);
    }

    public async Task<PagedResponse<SaleListItemDto>> GetListAsync(SaleFilter filter, CancellationToken ct)
    {
        var query = db.Sales.AsNoTracking();
        var sellerId = currentUser.IsManagerOrAdmin ? filter.SellerId : currentUser.Id;
        if (sellerId is { } seller)
            query = query.Where(s => s.SellerId == seller);
        if (filter.From is { } from)
            query = query.Where(s => s.ShopDate >= from);
        if (filter.To is { } to)
            query = query.Where(s => s.ShopDate <= to);
        if (filter.CustomerId is { } customerId)
            query = query.Where(s => s.CustomerId == customerId);
        if (filter.Status is { } status)
            query = query.Where(s => s.Status == status);
        if (filter.HasDebt is { } hasDebt)
            query = query.Where(s => s.DebtAmount > 0 == hasDebt);
        if (filter.Number is { } number)
            query = query.Where(s => s.Number == number);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<SaleListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<SaleListItemDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<MyShiftDto>> GetMyShiftAsync(DateOnly? date, CancellationToken ct)
    {
        var day = date ?? ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);
        var sellerId = currentUser.Id;
        var sales = await db.Sales.AsNoTracking().Where(s => s.SellerId == sellerId && s.ShopDate == day)
            .OrderByDescending(s => s.Number)
            .ProjectTo<SaleListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        var payments = await db.SalePayments.AsNoTracking()
            .Where(p => p.Sale.SellerId == sellerId && p.ShopDate == day)
            .GroupBy(p => new { p.PaymentAccountId, p.PaymentAccount.Name, p.PaymentAccount.SortOrder })
            .OrderBy(g => g.Key.SortOrder)
            .Select(g => new PaymentDto(g.Key.PaymentAccountId, g.Key.Name, g.Sum(p => p.Amount)))
            .ToListAsync(ct);
        var completed = sales.Where(s => s.Status == SaleStatus.Completed).ToList();
        return GenericResponse<MyShiftDto>.Ok(new MyShiftDto(day, completed.Count, completed.Sum(s => s.Total),
            completed.Sum(s => s.DebtAmount), payments, sales));
    }

    /// <summary>Имя, цена и себестоимость копируются: будущие изменения товара не трогают старую прибыль.</summary>
    private static SaleItem NewItem(SaleItemInputDto input, Product product) => new()
    {
        ProductId = product.Id,
        ProductName = product.Name,
        Unit = product.Unit,
        Quantity = input.Quantity,
        ListPrice = product.SalePrice,
        UnitPrice = input.UnitPrice,
        CostPrice = product.AverageCost,
        LineTotal = Money.Line(input.Quantity, input.UnitPrice)
    };

    private async Task<int> ApproveAsync(string? pin, CancellationToken ct)
    {
        if (currentUser.IsManagerOrAdmin)
            return currentUser.Id;
        if (string.IsNullOrWhiteSpace(pin))
            throw new BusinessException("Нарх аз ҳадди ақал паст аст, иҷозати мудир лозим");
        return await pins.VerifyApproverAsync(pin, ct);
    }

    /// <summary>Строка счётчика заблокирована до конца транзакции, поэтому номера идут без дублей и пропусков.</summary>
    private async Task<int> NextNumberAsync(DateOnly shopDate, CancellationToken ct) =>
        (await db.Database.SqlQuery<int>($"""
            INSERT INTO daily_counters (shop_date, last_number) VALUES ({shopDate}, 1)
            ON CONFLICT (shop_date) DO UPDATE SET last_number = daily_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(ct))[0];

    private async Task<SaleDto> FindDtoAsync(int id, CancellationToken ct)
    {
        var sale = await db.Sales.AsNoTracking().Where(s => s.Id == id)
            .ProjectTo<SaleDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw NotFound();
        return currentUser.CanSeeCost
            ? sale
            : sale with { Items = sale.Items.Select(i => i with { CostPrice = null }).ToList() };
    }

    private static BusinessException NotFound() => BusinessException.NotFound("Фурӯш ёфт нашуд");
}
