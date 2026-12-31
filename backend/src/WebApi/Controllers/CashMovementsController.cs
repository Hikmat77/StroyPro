using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;

namespace WebApi.Controllers;

[ApiVersion(1)]
[Authorize(Roles = Roles.AdminOrManager)]
[Route("api/v{version:apiVersion}/cash-movements")]
public class CashMovementsController(ICashMovementService movements) : ApiControllerBase
{
    /// <summary>Ака аз касса пул гирифт (Out) ё ба касса монд (In)</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<CashMovementDto>>> Create(CreateCashMovementDto dto, CancellationToken ct) =>
        Respond(await movements.CreateAsync(dto, ct));

    /// <summary>Рӯйхат</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CashMovementDto>>> GetList([FromQuery] CashMovementFilter filter, CancellationToken ct) =>
        Respond(await movements.GetListAsync(filter, ct));
}
