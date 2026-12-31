using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface ICategoryService
{
    Task<GenericResponse<IReadOnlyList<CategoryDto>>> GetListAsync(bool includeInactive, CancellationToken ct);
    Task<GenericResponse<CategoryDto>> CreateAsync(SaveCategoryDto dto, CancellationToken ct);
    Task<GenericResponse<CategoryDto>> UpdateAsync(int id, SaveCategoryDto dto, CancellationToken ct);
}

public interface IPaymentAccountService
{
    Task<GenericResponse<IReadOnlyList<PaymentAccountDto>>> GetListAsync(bool includeInactive, CancellationToken ct);
    Task<GenericResponse<PaymentAccountDto>> CreateAsync(CreatePaymentAccountDto dto, CancellationToken ct);
    Task<GenericResponse<PaymentAccountDto>> UpdateAsync(int id, UpdatePaymentAccountDto dto, CancellationToken ct);
}
