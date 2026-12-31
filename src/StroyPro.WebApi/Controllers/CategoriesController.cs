using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
public class CategoriesController(ICategoryService categories) : ApiControllerBase
{
    /// <summary>Гурӯҳҳои мол</summary>
    [HttpGet]
    public async Task<ActionResult<GenericResponse<IReadOnlyList<CategoryDto>>>> GetList(bool includeInactive, CancellationToken ct) =>
        Respond(await categories.GetListAsync(includeInactive, ct));

    /// <summary>Гурӯҳи нав</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPost]
    public async Task<ActionResult<GenericResponse<CategoryDto>>> Create(SaveCategoryDto dto, CancellationToken ct) =>
        Respond(await categories.CreateAsync(dto, ct));

    /// <summary>Иваз кардани гурӯҳ</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<CategoryDto>>> Update(int id, SaveCategoryDto dto, CancellationToken ct) =>
        Respond(await categories.UpdateAsync(id, dto, ct));
}
