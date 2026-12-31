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

public class StockService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    StockLedger stock,
    AuditWriter audit,
    TimeProvider time) : IStockService
{
    public async Task<PagedResponse<StockMovementDto>> GetMovementsAsync(StockMovementFilter filter, CancellationToken ct)
    {
        var query = db.StockMovements.AsNoTracking();
        if (filter.ProductId is { } productId)
            query = query.Where(m => m.ProductId == productId);
        if (filter.Type is { } type)
            query = query.Where(m => m.Type == type);
        if (filter.From is { } from)
        {
            var start = ShopClock.DayStartUtc(from);
            query = query.Where(m => m.CreatedAt >= start);
        }
        if (filter.To is { } to)
        {
            var end = ShopClock.DayStartUtc(to.AddDays(1));
            query = query.Where(m => m.CreatedAt < end);
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<StockMovementDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<StockMovementDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<StockAdjustResultDto>> AdjustAsync(StockAdjustDto dto, CancellationToken ct)
    {
        Check.QuantityOrZero(dto.ActualQuantity, "Миқдори ҳақиқӣ");
        var result = await transactions.RunAsync(async () =>
        {
            var product = (await stock.LockProductsAsync([dto.ProductId], ct))[dto.ProductId];
            var old = product.Quantity;
            var difference = dto.ActualQuantity - old;

            // Вводится насчитанный остаток, поэтому повтор того же запроса ничего не меняет второй раз
            if (difference != 0)
            {
                stock.Move(product, StockMovementType.Adjustment, difference, product.AverageCost,
                    StockRefType.Adjustment, null, time.GetUtcNow().UtcDateTime, dto.Reason.Trim());
                audit.Add("StockAdjust", nameof(Product), product.Id, new { Quantity = old },
                    new { Quantity = dto.ActualQuantity, Reason = dto.Reason.Trim() });
            }
            return new StockAdjustResultDto(product.Id, old, dto.ActualQuantity, difference);
        }, ct);
        return GenericResponse<StockAdjustResultDto>.Ok(result,
            result.Difference == 0 ? "Бақия дуруст аст, тағйирот лозим нест" : "Бақия ислоҳ шуд");
    }

    public async Task<GenericResponse<StockVerifyDto>> VerifyAsync(CancellationToken ct)
    {
        // Один запрос = один снимок базы: продажи, идущие в этот момент, не дадут ложных расхождений
        var mismatches = await db.Products.AsNoTracking()
            .Select(p => new
            {
                p.Id, p.Code, p.Name, p.Quantity,
                Sum = db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => m.Quantity)
            })
            .Where(x => x.Quantity != x.Sum)
            .OrderBy(x => x.Id)
            .Select(x => new StockMismatchDto(x.Id, x.Code, x.Name, x.Quantity, x.Sum))
            .ToListAsync(ct);
        var count = await db.Products.CountAsync(ct);
        return GenericResponse<StockVerifyDto>.Ok(new StockVerifyDto(mismatches.Count == 0, count, mismatches),
            mismatches.Count == 0 ? "Анбор дуруст аст" : "Дар анбор фарқият ҳаст");
    }
}
