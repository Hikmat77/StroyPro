using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
[Authorize(Roles = Roles.AdminOrManager)]
public class StockController(IStockService stock) : ApiControllerBase
{
    /// <summary>Ҳаракати анбор: чӣ омад, чӣ рафт</summary>
    [HttpGet("movements")]
    public async Task<ActionResult<PagedResponse<StockMovementDto>>> GetMovements([FromQuery] StockMovementFilter filter, CancellationToken ct) =>
        Respond(await stock.GetMovementsAsync(filter, ct));

    /// <summary>Ислоҳи бақия баъди ҳисобкунӣ (сабаб ҳатмист)</summary>
    [HttpPost("adjust")]
    public async Task<ActionResult<GenericResponse<StockAdjustResultDto>>> Adjust(StockAdjustDto dto, CancellationToken ct) =>
        Respond(await stock.AdjustAsync(dto, ct));

    /// <summary>Санҷиш: бақия = ҷамъи ҳаракатҳо</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("verify")]
    [HttpGet("/api/v{version:apiVersion}/admin/stock/verify")]
    public async Task<ActionResult<GenericResponse<StockVerifyDto>>> Verify(CancellationToken ct) =>
        Respond(await stock.VerifyAsync(ct));
}
