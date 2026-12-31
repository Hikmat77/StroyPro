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
public class PurchasesController(IPurchaseService purchases) : ApiControllerBase
{
    /// <summary>Қабули мол: анбор, нархи миёна, пардохт ва қарз якбора</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<PurchaseDto>>> Create(CreatePurchaseDto dto, CancellationToken ct) =>
        Respond(await purchases.CreateAsync(dto, ct));

    /// <summary>Рӯйхати қабулҳо</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<PurchaseListItemDto>>> GetList([FromQuery] PurchaseFilter filter, CancellationToken ct) =>
        Respond(await purchases.GetListAsync(filter, ct));

    /// <summary>Як қабул бо молҳо</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<PurchaseDto>>> Get(int id, CancellationToken ct) =>
        Respond(await purchases.GetAsync(id, ct));
}
