using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class SupplierService(AppDbContext db, TimeProvider time) : ISupplierService
{
    public async Task<PagedResponse<SupplierDto>> GetListAsync(SupplierFilter filter, CancellationToken ct)
    {
        var suppliers = db.Suppliers.AsNoTracking();
        if (filter.IsActive is { } active)
            suppliers = suppliers.Where(s => s.IsActive == active);
        foreach (var word in SearchText.Words(filter.Search))
            suppliers = suppliers.Where(s => s.SearchName.Contains(word) || s.Phone!.Contains(word));

        var query = WithBalance(suppliers);
        if (filter.HasDebt is { } hasDebt)
            query = hasDebt ? query.Where(s => s.Balance > 0) : query.Where(s => s.Balance <= 0);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(s => s.Balance).ThenBy(s => s.Name).ThenBy(s => s.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Market, s.Note, s.IsActive, s.Balance))
            .ToListAsync(ct);
        return PagedResponse<SupplierDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<SupplierDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<SupplierDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<GenericResponse<SupplierDto>> CreateAsync(SaveSupplierDto dto, CancellationToken ct)
    {
        var supplier = new Supplier { CreatedAt = time.GetUtcNow().UtcDateTime };
        Apply(supplier, dto);
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);
        return GenericResponse<SupplierDto>.Ok(await FindDtoAsync(supplier.Id, ct), "Таъминкунанда илова шуд", 201);
    }

    public async Task<GenericResponse<SupplierDto>> UpdateAsync(int id, SaveSupplierDto dto, CancellationToken ct)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw NotFound();
        Apply(supplier, dto);
        await db.SaveChangesAsync(ct);
        return GenericResponse<SupplierDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    private static void Apply(Supplier supplier, SaveSupplierDto dto)
    {
        supplier.Name = dto.Name.Trim();
        supplier.SearchName = SearchText.Normalize(dto.Name);
        supplier.Phone = string.IsNullOrWhiteSpace(dto.Phone)
            ? null
            : PhoneNumber.Normalize(dto.Phone) ?? throw new BusinessException(Msg.BadPhone);
        supplier.Market = dto.Market?.Trim();
        supplier.Note = dto.Note?.Trim();
        supplier.IsActive = dto.IsActive;
    }

    private sealed class Row
    {
        public int Id { get; init; }
        public required string Name { get; init; }
        public string? Phone { get; init; }
        public string? Market { get; init; }
        public string? Note { get; init; }
        public bool IsActive { get; init; }
        public decimal Balance { get; init; }
    }

    private static IQueryable<Row> WithBalance(IQueryable<Supplier> suppliers) => suppliers.Select(s => new Row
    {
        Id = s.Id, Name = s.Name, Phone = s.Phone, Market = s.Market, Note = s.Note, IsActive = s.IsActive,
        Balance = s.Ledger.Sum(e => e.Amount)
    });

    private async Task<SupplierDto> FindDtoAsync(int id, CancellationToken ct) =>
        await WithBalance(db.Suppliers.AsNoTracking().Where(s => s.Id == id))
            .Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Market, s.Note, s.IsActive, s.Balance))
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Таъминкунанда ёфт нашуд");
}
