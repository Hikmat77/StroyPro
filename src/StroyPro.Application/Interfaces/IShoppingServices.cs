using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface IProductRequestService
{
    Task<GenericResponse<ProductRequestDto>> CreateAsync(CreateProductRequestDto dto, CancellationToken ct);
    Task<PagedResponse<ProductRequestDto>> GetListAsync(ProductRequestFilter filter, CancellationToken ct);
    Task<GenericResponse<ProductRequestDto>> SetStatusAsync(int id, UpdateProductRequestStatusDto dto, CancellationToken ct);
}

public interface IShoppingTripService
{
    Task<GenericResponse<IReadOnlyList<ShoppingSuggestionDto>>> SuggestAsync(CancellationToken ct);
    Task<PagedResponse<TripListItemDto>> GetListAsync(TripFilter filter, CancellationToken ct);
    Task<GenericResponse<TripDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<TripDto>> CreateAsync(CreateTripDto dto, CancellationToken ct);
    Task<GenericResponse<TripDto>> UpdateAsync(int id, UpdateTripDto dto, CancellationToken ct);
    Task<GenericResponse<TripDto>> AddItemAsync(int id, TripItemInputDto dto, CancellationToken ct);
    Task<GenericResponse<TripDto>> UpdateItemAsync(int id, int itemId, UpdateTripItemDto dto, CancellationToken ct);
    Task<GenericResponse<TripDto>> RemoveItemAsync(int id, int itemId, CancellationToken ct);
}
