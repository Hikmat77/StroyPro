using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
public class AuthController(IAuthService auth) : ApiControllerBase
{
    /// <summary>Воридшавӣ: телефон + парол → токен</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<GenericResponse<LoginResultDto>>> Login(LoginDto dto, CancellationToken ct) =>
        Respond(await auth.LoginAsync(dto, ct));

    /// <summary>Ман кистам: ном, нақш</summary>
    [HttpGet("me")]
    public async Task<ActionResult<GenericResponse<MeDto>>> Me(CancellationToken ct) =>
        Respond(await auth.GetMeAsync(ct));

    /// <summary>Иваз кардани пароли худ (токени нав бармегардад)</summary>
    [HttpPost("change-password")]
    public async Task<ActionResult<GenericResponse<LoginResultDto>>> ChangePassword(ChangePasswordDto dto, CancellationToken ct) =>
        Respond(await auth.ChangePasswordAsync(dto, ct));

    /// <summary>PIN барои иҷозати тахфиф (мудир ва соҳиб)</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPost("set-pin")]
    public async Task<ActionResult<GenericResponse<bool>>> SetPin(SetPinDto dto, CancellationToken ct) =>
        Respond(await auth.SetPinAsync(dto, ct));
}
