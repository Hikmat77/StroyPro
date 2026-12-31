using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class CategoryService(AppDbContext db, IMapper mapper, VersionedCache cache) : ICategoryService
{
    public async Task<GenericResponse<IReadOnlyList<CategoryDto>>> GetListAsync(bool includeInactive, CancellationToken ct)
    {
        var all = await cache.GetAsync(VersionedCache.Categories, () => db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ProjectTo<CategoryDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct));
        return GenericResponse<IReadOnlyList<CategoryDto>>.Ok(all.Where(c => includeInactive || c.IsActive).ToList());
    }

    public async Task<GenericResponse<CategoryDto>> CreateAsync(SaveCategoryDto dto, CancellationToken ct)
    {
        var category = new Category();
        db.Categories.Add(category);
        await SaveAsync(category, dto, ct);
        return GenericResponse<CategoryDto>.Ok(mapper.Map<CategoryDto>(category), "Гурӯҳ илова шуд", 201);
    }

    public async Task<GenericResponse<CategoryDto>> UpdateAsync(int id, SaveCategoryDto dto, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw BusinessException.NotFound("Гурӯҳ ёфт нашуд");
        await SaveAsync(category, dto, ct);
        return GenericResponse<CategoryDto>.Ok(mapper.Map<CategoryDto>(category), "Сабт шуд");
    }

    private async Task SaveAsync(Category category, SaveCategoryDto dto, CancellationToken ct)
    {
        var name = dto.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != category.Id, ct))
            throw BusinessException.Conflict("Гурӯҳ бо ин ном аллакай ҳаст");
        (category.Name, category.SortOrder, category.IsActive) = (name, dto.SortOrder, dto.IsActive);
        await db.SaveChangesAsync(ct);
        cache.Invalidate(VersionedCache.Categories);
    }
}
