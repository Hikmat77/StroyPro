using Application.Common;
using Application.DTOs;

namespace Application.Interfaces;

public interface ISupplierService
{
    Task<PagedResponse<SupplierDto>> GetListAsync(SupplierFilter filter, CancellationToken ct);
    Task<GenericResponse<SupplierDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<SupplierDto>> CreateAsync(SaveSupplierDto dto, CancellationToken ct);
    Task<GenericResponse<SupplierDto>> UpdateAsync(int id, SaveSupplierDto dto, CancellationToken ct);
}

public interface IPurchaseService
{
    Task<GenericResponse<PurchaseDto>> CreateAsync(CreatePurchaseDto dto, CancellationToken ct);
    Task<GenericResponse<PurchaseDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<PurchaseDto>> VoidAsync(int id, VoidDocumentDto dto, CancellationToken ct);
    Task<PagedResponse<PurchaseListItemDto>> GetListAsync(PurchaseFilter filter, CancellationToken ct);
}

public interface IStockService
{
    Task<PagedResponse<StockMovementDto>> GetMovementsAsync(StockMovementFilter filter, CancellationToken ct);
    Task<GenericResponse<StockAdjustResultDto>> AdjustAsync(StockAdjustDto dto, CancellationToken ct);
    Task<GenericResponse<StockVerifyDto>> VerifyAsync(CancellationToken ct);
}
