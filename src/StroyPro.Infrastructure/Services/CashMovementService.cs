using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class CashMovementService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    MoneyGuard guard,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : ICashMovementService
{
    public async Task<GenericResponse<CashMovementDto>> CreateAsync(CreateCashMovementDto dto, CancellationToken ct)
    {
        Check.ClientId(dto.ClientId);
        Check.PositiveMoney(dto.Amount, "Маблағ");
        if (!Enum.IsDefined(dto.Type))
            throw new BusinessException("Намуди амал бояд In ё Out бошад");
        var createdAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, time.GetUtcNow().UtcDateTime);
        var shopDate = ShopClock.ShopDate(createdAt);

        var (id, isNew) = await transactions.RunAsync(async () =>
        {
            var existing = await db.CashMovements.Where(m => m.ClientId == dto.ClientId).Select(m => m.Id).FirstOrDefaultAsync(ct);
            if (existing != 0)
                return (existing, false);
            await guard.EnterDaysAsync(ct, shopDate);
            var movement = new CashMovement
            {
                ClientId = dto.ClientId,
                Type = dto.Type,
                Amount = dto.Amount,
                ShopDate = shopDate,
                Note = dto.Note.Trim(),
                UserId = currentUser.Id,
                CreatedAt = createdAt
            };
            db.CashMovements.Add(movement);
            await db.SaveChangesAsync(ct);
            audit.Add("Create", nameof(CashMovement), movement.Id, null,
                new { movement.Type, movement.Amount, movement.ShopDate, movement.Note });
            return (movement.Id, true);
        }, ct);

        var result = await db.CashMovements.AsNoTracking().Where(m => m.Id == id)
            .ProjectTo<CashMovementDto>(mapper.ConfigurationProvider).SingleAsync(ct);
        return isNew
            ? GenericResponse<CashMovementDto>.Ok(result, "Сабт шуд", 201)
            : GenericResponse<CashMovementDto>.Ok(result, "Ин амал пештар сабт шуда буд");
    }

    public async Task<PagedResponse<CashMovementDto>> GetListAsync(CashMovementFilter filter, CancellationToken ct)
    {
        var query = db.CashMovements.AsNoTracking();
        if (filter.From is { } from)
            query = query.Where(m => m.ShopDate >= from);
        if (filter.To is { } to)
            query = query.Where(m => m.ShopDate <= to);
        if (filter.Type is { } type)
            query = query.Where(m => m.Type == type);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<CashMovementDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<CashMovementDto>.Ok(items, total, filter);
    }
}
