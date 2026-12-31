using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface IReportService
{
    Task<GenericResponse<DashboardDto>> GetDashboardAsync(CancellationToken ct);
    Task<GenericResponse<PeriodReportDto>> GetPeriodAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<GenericResponse<ProductsReportDto>> GetProductsAsync(DateOnly? from, DateOnly? to, TopBy topBy, int slowDays, int take, CancellationToken ct);
    Task<GenericResponse<IReadOnlyList<SellerReportDto>>> GetSellersAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<GenericResponse<ChartsDto>> GetChartsAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
}

/// <summary>Работа по расписанию: готовые итоги дней и уведомления.</summary>
public interface IMaintenanceService
{
    /// <summary>Считает итоги последних дней, которых ещё нет в DailySummary. Возвращает число дней.</summary>
    Task<int> BuildDailySummariesAsync(CancellationToken ct);
    Task<int> NotifyLowStockAsync(CancellationToken ct);
    Task<int> NotifyDueDebtsAsync(CancellationToken ct);
}

public interface INotificationService
{
    Task<PagedResponse<NotificationDto>> GetListAsync(NotificationFilter filter, CancellationToken ct);
    Task<GenericResponse<bool>> MarkReadAsync(int? id, CancellationToken ct);
}

public interface IAuditService
{
    Task<PagedResponse<AuditDto>> GetListAsync(AuditFilter filter, CancellationToken ct);
}
