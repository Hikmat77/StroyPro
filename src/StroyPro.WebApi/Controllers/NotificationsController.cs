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
public class NotificationsController(INotificationService notifications) : ApiControllerBase
{
    /// <summary>Огоҳиномаҳо</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<NotificationDto>>> GetList([FromQuery] NotificationFilter filter, CancellationToken ct) =>
        Respond(await notifications.GetListAsync(filter, ct));

    /// <summary>Хонда шуд</summary>
    [HttpPost("{id:int}/read")]
    public async Task<ActionResult<GenericResponse<bool>>> MarkRead(int id, CancellationToken ct) =>
        Respond(await notifications.MarkReadAsync(id, ct));

    /// <summary>Ҳамааш хонда шуд</summary>
    [HttpPost("read-all")]
    public async Task<ActionResult<GenericResponse<bool>>> MarkAllRead(CancellationToken ct) =>
        Respond(await notifications.MarkReadAsync(null, ct));
}
