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
[Route("api/v{version:apiVersion}/day-close")]
public class DayCloseController(IDayCloseService dayClose) : ApiControllerBase
{
    /// <summary>Ҳоло дар касса чанд пул бояд бошад ва чаро</summary>
    [HttpGet("preview")]
    public async Task<ActionResult<GenericResponse<DayClosePreviewDto>>> Preview(DateOnly? date, CancellationToken ct) =>
        Respond(await dayClose.PreviewAsync(date, ct));

    /// <summary>Пӯшидани касса: пули ҳисобшударо ворид кунед</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<DayCloseDto>>> Close(CreateDayCloseDto dto, CancellationToken ct) =>
        Respond(await dayClose.CloseAsync(dto, ct));

    /// <summary>Рӯйхати рӯзҳои пӯшидашуда</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<DayCloseDto>>> GetList([FromQuery] DateRangeQuery filter, CancellationToken ct) =>
        Respond(await dayClose.GetListAsync(filter, ct));

    /// <summary>Як рӯз</summary>
    [HttpGet("{date}")]
    public async Task<ActionResult<GenericResponse<DayCloseDto>>> Get(DateOnly date, CancellationToken ct) =>
        Respond(await dayClose.GetAsync(date, ct));

    /// <summary>Ислоҳи рӯзи пӯшидашуда (танҳо Admin)</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{date}")]
    public async Task<ActionResult<GenericResponse<DayCloseDto>>> Correct(DateOnly date, CorrectDayCloseDto dto, CancellationToken ct) =>
        Respond(await dayClose.CorrectAsync(date, dto, ct));
}
