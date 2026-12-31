using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
public class SalesController(ISaleService sales) : ApiControllerBase
{
    /// <summary>Фурӯш: пардохти омехта, қарз, тахфиф. Такрор бо ҳамон clientId дубора сабт намешавад</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<SaleDto>>> Create(CreateSaleDto dto, CancellationToken ct) =>
        Respond(await sales.CreateAsync(dto, ct));

    /// <summary>Рӯйхати фурӯшҳо (фурӯшанда танҳо фурӯшҳои худро мебинад)</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SaleListItemDto>>> GetList([FromQuery] SaleFilter filter, CancellationToken ct) =>
        Respond(await sales.GetListAsync(filter, ct));

    /// <summary>Басти ман: фурӯшҳо ва пулҳои қабулкардаи ман дар рӯз</summary>
    [HttpGet("my-shift")]
    public async Task<ActionResult<GenericResponse<MyShiftDto>>> GetMyShift(DateOnly? date, CancellationToken ct) =>
        Respond(await sales.GetMyShiftAsync(date, ct));

    /// <summary>Як фурӯш бо молҳо ва пардохтҳо</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<SaleDto>>> Get(int id, CancellationToken ct) =>
        Respond(await sales.GetAsync(id, ct));

    /// <summary>Бекор кардани фурӯш (сабаб ҳатмист): мол, пул ва қарз бармегарданд</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPost("{id:int}/void")]
    public async Task<ActionResult<GenericResponse<SaleDto>>> Void(int id, VoidSaleDto dto, CancellationToken ct) =>
        Respond(await sales.VoidAsync(id, dto, ct));
}
