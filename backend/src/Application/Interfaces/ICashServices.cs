using Application.Common;
using Application.DTOs;

namespace Application.Interfaces;

public interface IExpenseService
{
    Task<GenericResponse<IReadOnlyList<ExpenseCategoryDto>>> GetCategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<GenericResponse<ExpenseCategoryDto>> SaveCategoryAsync(int? id, SaveExpenseCategoryDto dto, CancellationToken ct);
    Task<GenericResponse<ExpenseDto>> CreateAsync(CreateExpenseDto dto, CancellationToken ct);
    Task<GenericResponse<ExpenseDto>> VoidAsync(int id, VoidDocumentDto dto, CancellationToken ct);
    Task<PagedResponse<ExpenseDto>> GetListAsync(ExpenseFilter filter, CancellationToken ct);
}

public interface ICashMovementService
{
    Task<GenericResponse<CashMovementDto>> CreateAsync(CreateCashMovementDto dto, CancellationToken ct);
    Task<PagedResponse<CashMovementDto>> GetListAsync(CashMovementFilter filter, CancellationToken ct);
}

public interface IDayCloseService
{
    Task<GenericResponse<DayClosePreviewDto>> PreviewAsync(DateOnly? date, CancellationToken ct);
    Task<GenericResponse<DayCloseDto>> CloseAsync(CreateDayCloseDto dto, CancellationToken ct);
    Task<GenericResponse<DayCloseDto>> CorrectAsync(DateOnly date, CorrectDayCloseDto dto, CancellationToken ct);
    Task<GenericResponse<DayCloseDto>> GetAsync(DateOnly date, CancellationToken ct);
    Task<PagedResponse<DayCloseDto>> GetListAsync(DateRangeQuery filter, CancellationToken ct);
}
