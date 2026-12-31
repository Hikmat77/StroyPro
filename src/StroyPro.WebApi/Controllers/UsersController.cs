using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

/// <summary>Кормандон (танҳо Admin)</summary>
[ApiVersion(1)]
[Authorize(Roles = Roles.Admin)]
public class UsersController(IUserService users) : ApiControllerBase
{
    /// <summary>Рӯйхати кормандон</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserDto>>> GetList([FromQuery] UserFilter filter, CancellationToken ct) =>
        Respond(await users.GetListAsync(filter, ct));

    /// <summary>Як корманд</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<UserDto>>> Get(int id, CancellationToken ct) =>
        Respond(await users.GetAsync(id, ct));

    /// <summary>Корманди нав</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<UserDto>>> Create(CreateUserDto dto, CancellationToken ct) =>
        Respond(await users.CreateAsync(dto, ct));

    /// <summary>Иваз кардани ном, телефон, нақш ё хомӯш кардан</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<UserDto>>> Update(int id, UpdateUserDto dto, CancellationToken ct) =>
        Respond(await users.UpdateAsync(id, dto, ct));

    /// <summary>Пароли нав барои корманд</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<ActionResult<GenericResponse<bool>>> ResetPassword(int id, ResetPasswordDto dto, CancellationToken ct) =>
        Respond(await users.ResetPasswordAsync(id, dto, ct));
}
