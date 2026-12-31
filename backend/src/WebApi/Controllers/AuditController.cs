using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;

namespace WebApi.Controllers;

[ApiVersion(1)]
[Authorize(Roles = Roles.Admin)]
public class AuditController(IAuditService audit) : ApiControllerBase
{
    /// <summary>Кӣ, кай ва чиро иваз кард (танҳо Admin)</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<AuditDto>>> GetList([FromQuery] AuditFilter filter, CancellationToken ct) =>
        Respond(await audit.GetListAsync(filter, ct));
}
