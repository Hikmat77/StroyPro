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

public class ProductRequestService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider time) : IProductRequestService
{
    public async Task<GenericResponse<ProductRequestDto>> CreateAsync(CreateProductRequestDto dto, CancellationToken ct)
    {
        var text = dto.Text?.Trim();
        if (string.IsNullOrEmpty(text) && dto.ProductId is null)
            throw new BusinessException("Нависед, ки чӣ пурсиданд");
        var phone = string.IsNullOrWhiteSpace(dto.CustomerPhone)
            ? null
            : PhoneNumber.Normalize(dto.CustomerPhone) ?? throw new BusinessException(Msg.BadPhone);

        var (id, isNew) = await transactions.RunAsync(async () =>
        {
            // Два продавца записали одно и то же одновременно: второй увеличит счётчик первого
            await transactions.LockAsync(AppLock.ProductRequest, 0, shared: false, ct);
            var now = time.GetUtcNow().UtcDateTime;
            var active = db.ProductRequests.Where(r =>
                r.Status == ProductRequestStatus.Open || r.Status == ProductRequestStatus.InShoppingList);

            ProductRequest? request;
            if (dto.ProductId is { } productId)
            {
                text = await db.Products.Where(p => p.Id == productId).Select(p => p.Name).FirstOrDefaultAsync(ct)
                    ?? throw BusinessException.NotFound("Мол ёфт нашуд");
                request = await active.FirstOrDefaultAsync(r => r.ProductId == productId, ct);
            }
            else
            {
                request = (await active.ToListAsync(ct)).Find(r => RequestMatcher.IsSame(r.Text, text!));
            }

            var created = request is null;
            if (request is null)
            {
                request = new ProductRequest
                {
                    Text = text!,
                    ProductId = dto.ProductId,
                    Status = ProductRequestStatus.Open,
                    CreatedById = currentUser.Id,
                    CreatedAt = now
                };
                db.ProductRequests.Add(request);
            }
            request.AskCount++;
            request.LastAskedAt = now;
            request.CustomerPhone = phone ?? request.CustomerPhone;
            await db.SaveChangesAsync(ct);
            return (request.Id, created);
        }, ct);

        var result = await FindDtoAsync(id, ct);
        return isNew
            ? GenericResponse<ProductRequestDto>.Ok(result, "Навишта шуд", 201)
            : GenericResponse<ProductRequestDto>.Ok(result, $"Инро аллакай {result.AskCount} маротиба пурсиданд");
    }

    public async Task<PagedResponse<ProductRequestDto>> GetListAsync(ProductRequestFilter filter, CancellationToken ct)
    {
        var query = db.ProductRequests.AsNoTracking();
        if (filter.Status is { } status)
            query = query.Where(r => r.Status == status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.AskCount).ThenByDescending(r => r.LastAskedAt).ThenBy(r => r.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<ProductRequestDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<ProductRequestDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<ProductRequestDto>> SetStatusAsync(int id, UpdateProductRequestStatusDto dto, CancellationToken ct)
    {
        if (!Enum.IsDefined(dto.Status))
            throw new BusinessException("Ҳолат нодуруст аст");
        var request = await db.ProductRequests.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound();
        request.Status = dto.Status;
        await db.SaveChangesAsync(ct);
        return GenericResponse<ProductRequestDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    private async Task<ProductRequestDto> FindDtoAsync(int id, CancellationToken ct) =>
        await db.ProductRequests.AsNoTracking().Where(r => r.Id == id)
            .ProjectTo<ProductRequestDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Дархост ёфт нашуд");
}
