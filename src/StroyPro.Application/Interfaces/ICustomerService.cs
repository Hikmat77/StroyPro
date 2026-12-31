using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface ICustomerService
{
    Task<PagedResponse<CustomerDto>> GetListAsync(CustomerFilter filter, CancellationToken ct);
    Task<GenericResponse<CustomerDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<CustomerDto>> CreateAsync(SaveCustomerDto dto, CancellationToken ct);
    Task<GenericResponse<CustomerDto>> UpdateAsync(int id, SaveCustomerDto dto, CancellationToken ct);
    Task<PagedResponse<DebtorDto>> GetDebtorsAsync(DebtorFilter filter, CancellationToken ct);
    Task<PagedResponse<LedgerEntryDto>> GetLedgerAsync(int id, PagedQuery query, CancellationToken ct);
    Task<GenericResponse<LedgerResultDto>> PayAsync(int id, LedgerPaymentInputDto dto, CancellationToken ct);
    Task<GenericResponse<LedgerResultDto>> AdjustAsync(int id, LedgerAdjustmentInputDto dto, CancellationToken ct);
}
