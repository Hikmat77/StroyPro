using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface IProductService
{
    Task<PagedResponse<ProductListItemDto>> GetListAsync(ProductFilter filter, CancellationToken ct);
    Task<GenericResponse<ProductDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<CatalogDto>> GetCatalogAsync(DateTimeOffset? since, CancellationToken ct);
    Task<GenericResponse<ProductDto>> CreateAsync(CreateProductDto dto, CancellationToken ct);
    Task<GenericResponse<ProductDto>> UpdateAsync(int id, UpdateProductDto dto, CancellationToken ct);
    Task<GenericResponse<ProductDto>> SetFavoriteAsync(int id, SetFavoriteDto dto, CancellationToken ct);
    Task<PagedResponse<PriceHistoryDto>> GetPriceHistoryAsync(int id, PagedQuery query, CancellationToken ct);
}
