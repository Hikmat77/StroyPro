using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

/// <summary>Ҳисоботҳо. Фоидаро танҳо Admin мебинад, ба мудир null меояд</summary>
[ApiVersion(1)]
[Authorize(Roles = Roles.AdminOrManager)]
public class ReportsController(IReportService reports) : ApiControllerBase
{
    /// <summary>Экрани асосии ака: имрӯз, дирӯз, касса, қарзҳо</summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<GenericResponse<DashboardDto>>> Dashboard(CancellationToken ct) =>
        Respond(await reports.GetDashboardAsync(ct));

    /// <summary>Ҳисобот барои давра (бе сана — имрӯз)</summary>
    [HttpGet("period")]
    public async Task<ActionResult<GenericResponse<PeriodReportDto>>> Period(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Respond(await reports.GetPeriodAsync(from, to, ct));

    /// <summary>Молҳо: беҳтарин, суст, тамомшаванда, манфӣ, «нест»</summary>
    [HttpGet("products")]
    public async Task<ActionResult<GenericResponse<ProductsReportDto>>> Products(DateOnly? from, DateOnly? to,
        CancellationToken ct, TopBy topBy = TopBy.Amount, int slowDays = 30, int take = 20) =>
        Respond(await reports.GetProductsAsync(from, to, topBy, slowDays, take, ct));

    /// <summary>Фурӯши ҳар корманд (бе сана — имрӯз)</summary>
    [HttpGet("sellers")]
    public async Task<ActionResult<GenericResponse<IReadOnlyList<SellerReportDto>>>> Sellers(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Respond(await reports.GetSellersAsync(from, to, ct));

    /// <summary>Графикҳо: рӯзҳо, соатҳо, гурӯҳҳо (бе сана — 30 рӯз)</summary>
    [HttpGet("charts")]
    public async Task<ActionResult<GenericResponse<ChartsDto>>> Charts(DateOnly? from, DateOnly? to, CancellationToken ct) =>
        Respond(await reports.GetChartsAsync(from, to, ct));
}
