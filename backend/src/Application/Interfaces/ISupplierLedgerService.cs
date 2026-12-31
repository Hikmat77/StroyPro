using Application.Common;
using Application.DTOs;

namespace Application.Interfaces;

/// <summary>Наши долги поставщикам.</summary>
public interface ISupplierLedgerService
{
    Task<PagedResponse<LedgerEntryDto>> GetLedgerAsync(int id, PagedQuery query, CancellationToken ct);
    Task<GenericResponse<LedgerResultDto>> PayAsync(int id, LedgerPaymentInputDto dto, CancellationToken ct);
    Task<GenericResponse<LedgerResultDto>> AdjustAsync(int id, LedgerAdjustmentInputDto dto, CancellationToken ct);
}
