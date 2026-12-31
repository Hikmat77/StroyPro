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

public class ShoppingTripService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider time) : IShoppingTripService
{
    public async Task<GenericResponse<IReadOnlyList<ShoppingSuggestionDto>>> SuggestAsync(CancellationToken ct)
    {
        var today = ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);
        var from = today.AddDays(-ShoppingListBuilder.HistoryDays);

        var requests = await db.ProductRequests.AsNoTracking()
            .Where(r => r.Status == ProductRequestStatus.Open)
            .Select(r => new RequestInput(r.Id, r.Text, r.ProductId, r.AskCount))
            .ToListAsync(ct);
        var sold = await db.SaleItems.AsNoTracking()
            .Where(i => i.Sale.Status == SaleStatus.Completed && i.Sale.ShopDate > from && i.Sale.ShopDate <= today)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.ProductId, x => x.Quantity, ct);
        // То, что уже в незавершённом списке, второй раз не предлагаем
        var planned = await db.ShoppingTripItems
            .Where(i => i.Trip.Status != ShoppingTripStatus.Done && i.ProductId != null)
            .Select(i => i.ProductId!.Value).Distinct().ToListAsync(ct);
        var products = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && !planned.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Unit, p.Quantity, p.MinStock })
            .ToListAsync(ct);

        var suggestions = ShoppingListBuilder.Build(requests, products
            .Select(p => new ProductInput(p.Id, p.Name, p.Unit, p.Quantity, p.MinStock, sold.GetValueOrDefault(p.Id)))
            .ToList());
        return GenericResponse<IReadOnlyList<ShoppingSuggestionDto>>.Ok(suggestions
            .Select(s => new ShoppingSuggestionDto(s.ProductId, s.ProductRequestId, s.Text, s.Unit, s.InStock,
                s.SoldPerDay, s.AskCount, s.SuggestedQuantity,
                Enum.GetValues<SuggestionReason>().Where(r => r != SuggestionReason.None && s.Reasons.HasFlag(r))
                    .Select(r => r.ToString()).ToList()))
            .ToList());
    }

    public async Task<PagedResponse<TripListItemDto>> GetListAsync(TripFilter filter, CancellationToken ct)
    {
        var query = db.ShoppingTrips.AsNoTracking();
        if (filter.Status is { } status)
            query = query.Where(t => t.Status == status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(t => t.PlannedDate).ThenByDescending(t => t.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<TripListItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<TripListItemDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<TripDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<GenericResponse<TripDto>> CreateAsync(CreateTripDto dto, CancellationToken ct)
    {
        if (dto.Items.Count == 0)
            throw new BusinessException("Рӯйхат холӣ аст");
        var id = await transactions.RunAsync(async () =>
        {
            await transactions.LockAsync(AppLock.ProductRequest, 0, shared: false, ct);
            var trip = new ShoppingTrip
            {
                Title = dto.Title.Trim(),
                PlannedDate = dto.PlannedDate,
                Status = ShoppingTripStatus.Draft,
                CreatedById = currentUser.Id,
                CreatedAt = time.GetUtcNow().UtcDateTime
            };
            foreach (var item in dto.Items)
                trip.Items.Add(await NewItemAsync(item, ct));
            db.ShoppingTrips.Add(trip);
            await db.SaveChangesAsync(ct);
            return trip.Id;
        }, ct);
        return GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct), "Рӯйхати бозор тайёр шуд", 201);
    }

    public async Task<GenericResponse<TripDto>> UpdateAsync(int id, UpdateTripDto dto, CancellationToken ct)
    {
        if (!Enum.IsDefined(dto.Status))
            throw new BusinessException("Ҳолат нодуруст аст");
        await EditAsync(id, trip =>
        {
            trip.Title = dto.Title.Trim();
            trip.PlannedDate = dto.PlannedDate;
            trip.Status = dto.Status;
            if (dto.Status == ShoppingTripStatus.Done)
                foreach (var item in trip.Items.Where(i => i.ProductRequest is { Status: ProductRequestStatus.InShoppingList }))
                    // Не нашли на базаре — просьба снова открыта и попадёт в следующий список
                    item.ProductRequest!.Status = item.IsBought ? ProductRequestStatus.Bought : ProductRequestStatus.Open;
            return Task.CompletedTask;
        }, ct);
        return GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    public async Task<GenericResponse<TripDto>> AddItemAsync(int id, TripItemInputDto dto, CancellationToken ct)
    {
        await EditAsync(id, async trip => trip.Items.Add(await NewItemAsync(dto, ct)), ct);
        return GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct), "Илова шуд", 201);
    }

    public async Task<GenericResponse<TripDto>> UpdateItemAsync(int id, int itemId, UpdateTripItemDto dto, CancellationToken ct)
    {
        if (dto.BoughtQuantity is { } quantity)
            Check.Quantity(quantity, "Миқдори харидашуда");
        await EditAsync(id, trip =>
        {
            var item = trip.Items.Find(i => i.Id == itemId) ?? throw ItemNotFound();
            item.IsBought = dto.IsBought;
            item.BoughtQuantity = dto.IsBought ? dto.BoughtQuantity ?? item.SuggestedQuantity : null;
            item.Note = dto.Note?.Trim() ?? item.Note;
            if (trip.Status == ShoppingTripStatus.Draft)
                trip.Status = ShoppingTripStatus.InProgress;
            return Task.CompletedTask;
        }, ct);
        return GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct));
    }

    public async Task<GenericResponse<TripDto>> RemoveItemAsync(int id, int itemId, CancellationToken ct)
    {
        await EditAsync(id, trip =>
        {
            var item = trip.Items.Find(i => i.Id == itemId) ?? throw ItemNotFound();
            if (item.ProductRequest is { Status: ProductRequestStatus.InShoppingList } request)
                request.Status = ProductRequestStatus.Open;
            db.ShoppingTripItems.Remove(item);
            return Task.CompletedTask;
        }, ct);
        return GenericResponse<TripDto>.Ok(await FindDtoAsync(id, ct), "Нест карда шуд");
    }

    private Task EditAsync(int id, Func<ShoppingTrip, Task> edit, CancellationToken ct) =>
        transactions.RunAsync(async () =>
        {
            await transactions.LockAsync(AppLock.ProductRequest, 0, shared: false, ct);
            var trip = await db.ShoppingTrips.Include(t => t.Items).ThenInclude(i => i.ProductRequest)
                .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw NotFound();
            if (trip.Status == ShoppingTripStatus.Done)
                throw BusinessException.Conflict("Ин рӯйхат аллакай пӯшида шудааст");
            await edit(trip);
            return true;
        }, ct);

    private async Task<ShoppingTripItem> NewItemAsync(TripItemInputDto dto, CancellationToken ct)
    {
        Check.QuantityOrZero(dto.Quantity, "Миқдор");
        var item = new ShoppingTripItem
        {
            ProductId = dto.ProductId,
            ProductRequestId = dto.ProductRequestId,
            Text = dto.Text?.Trim() ?? "",
            SuggestedQuantity = dto.Quantity,
            Unit = dto.Unit ?? Unit.Piece,
            Note = dto.Note?.Trim()
        };
        if (dto.ProductRequestId is { } requestId)
        {
            var request = await db.ProductRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct)
                ?? throw BusinessException.NotFound("Дархост ёфт нашуд");
            if (request.Status != ProductRequestStatus.Open)
                throw BusinessException.Conflict($"«{request.Text}» аллакай дар рӯйхат ҳаст ё пӯшида шудааст");
            request.Status = ProductRequestStatus.InShoppingList;
            item.ProductId ??= request.ProductId;
            if (item.Text.Length == 0)
                item.Text = request.Text;
        }
        if (item.ProductId is { } productId)
        {
            var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct)
                ?? throw BusinessException.NotFound("Мол ёфт нашуд");
            item.Unit = product.Unit;
            if (item.Text.Length == 0)
                item.Text = product.Name;
        }
        if (item.Text.Length == 0)
            throw new BusinessException("Нависед, ки чӣ харидан лозим");
        return item;
    }

    private async Task<TripDto> FindDtoAsync(int id, CancellationToken ct) =>
        await db.ShoppingTrips.AsNoTracking().Where(t => t.Id == id)
            .ProjectTo<TripDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Рӯйхати бозор ёфт нашуд");

    private static BusinessException ItemNotFound() => BusinessException.NotFound("Ин сатр дар рӯйхат нест");
}
