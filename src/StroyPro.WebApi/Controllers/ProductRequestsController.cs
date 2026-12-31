using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
[Route("api/v{version:apiVersion}/product-requests")]
public class ProductRequestsController(IProductRequestService requests) : ApiControllerBase
{
    /// <summary>«Нест»: чизе, ки пурсиданд ва набуд. Такрор шумораро зиёд мекунад</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<ProductRequestDto>>> Create(CreateProductRequestDto dto, CancellationToken ct) =>
        Respond(await requests.CreateAsync(dto, ct));

    /// <summary>Рӯйхати «нест» аз рӯи шумораи пурсиш</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ProductRequestDto>>> GetList([FromQuery] ProductRequestFilter filter, CancellationToken ct) =>
        Respond(await requests.GetListAsync(filter, ct));

    /// <summary>Иваз кардани ҳолат (масалан, рад кардан)</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<GenericResponse<ProductRequestDto>>> SetStatus(int id, UpdateProductRequestStatusDto dto, CancellationToken ct) =>
        Respond(await requests.SetStatusAsync(id, dto, ct));
}
