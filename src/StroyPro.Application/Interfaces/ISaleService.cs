using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface ISaleService
{
    Task<GenericResponse<SaleDto>> CreateAsync(CreateSaleDto dto, CancellationToken ct);
    Task<GenericResponse<SaleDto>> GetAsync(int id, CancellationToken ct);
    Task<PagedResponse<SaleListItemDto>> GetListAsync(SaleFilter filter, CancellationToken ct);
    Task<GenericResponse<SaleDto>> VoidAsync(int id, VoidSaleDto dto, CancellationToken ct);
    Task<GenericResponse<MyShiftDto>> GetMyShiftAsync(DateOnly? date, CancellationToken ct);
}
