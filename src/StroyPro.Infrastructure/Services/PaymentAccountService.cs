using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class PaymentAccountService(AppDbContext db, IMapper mapper, VersionedCache cache) : IPaymentAccountService
{
    public async Task<GenericResponse<IReadOnlyList<PaymentAccountDto>>> GetListAsync(bool includeInactive, CancellationToken ct)
    {
        var all = await cache.GetAsync(VersionedCache.PaymentAccounts, () => db.PaymentAccounts.AsNoTracking()
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name)
            .ProjectTo<PaymentAccountDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct));
        return GenericResponse<IReadOnlyList<PaymentAccountDto>>.Ok(all.Where(a => includeInactive || a.IsActive).ToList());
    }

    public async Task<GenericResponse<PaymentAccountDto>> CreateAsync(CreatePaymentAccountDto dto, CancellationToken ct)
    {
        var account = new PaymentAccount { IsCash = dto.IsCash };
        db.PaymentAccounts.Add(account);
        await SaveAsync(account, dto.Name, dto.SortOrder, isActive: true, ct);
        return GenericResponse<PaymentAccountDto>.Ok(mapper.Map<PaymentAccountDto>(account), "Ҳисоб илова шуд", 201);
    }

    public async Task<GenericResponse<PaymentAccountDto>> UpdateAsync(int id, UpdatePaymentAccountDto dto, CancellationToken ct)
    {
        var account = await db.PaymentAccounts.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw BusinessException.NotFound("Ҳисоб ёфт нашуд");
        await SaveAsync(account, dto.Name, dto.SortOrder, dto.IsActive, ct);
        return GenericResponse<PaymentAccountDto>.Ok(mapper.Map<PaymentAccountDto>(account), "Сабт шуд");
    }

    private async Task SaveAsync(PaymentAccount account, string rawName, int sortOrder, bool isActive, CancellationToken ct)
    {
        var name = rawName.Trim();
        if (await db.PaymentAccounts.AnyAsync(a => a.Name.ToLower() == name.ToLower() && a.Id != account.Id, ct))
            throw BusinessException.Conflict("Ҳисоб бо ин ном аллакай ҳаст");
        (account.Name, account.SortOrder, account.IsActive) = (name, sortOrder, isActive);
        await db.SaveChangesAsync(ct);
        cache.Invalidate(VersionedCache.PaymentAccounts);
    }
}
