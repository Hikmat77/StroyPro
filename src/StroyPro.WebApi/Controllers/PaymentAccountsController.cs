using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
[Route("api/v{version:apiVersion}/payment-accounts")]
public class PaymentAccountsController(IPaymentAccountService accounts) : ApiControllerBase
{
    /// <summary>Ҳисобҳо: Нақд, Alif, DC, Дигар</summary>
    [HttpGet]
    public async Task<ActionResult<GenericResponse<IReadOnlyList<PaymentAccountDto>>>> GetList(bool includeInactive, CancellationToken ct) =>
        Respond(await accounts.GetListAsync(includeInactive, ct));

    /// <summary>Ҳисоби нав</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<GenericResponse<PaymentAccountDto>>> Create(CreatePaymentAccountDto dto, CancellationToken ct) =>
        Respond(await accounts.CreateAsync(dto, ct));

    /// <summary>Иваз кардани ҳисоб</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<PaymentAccountDto>>> Update(int id, UpdatePaymentAccountDto dto, CancellationToken ct) =>
        Respond(await accounts.UpdateAsync(id, dto, ct));
}
