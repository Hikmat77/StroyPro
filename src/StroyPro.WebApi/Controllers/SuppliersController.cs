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
public class SuppliersController(ISupplierService suppliers, ISupplierLedgerService ledger) : ApiControllerBase
{
    /// <summary>Таъминкунандагон ва қарзи мо ба онҳо</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SupplierDto>>> GetList([FromQuery] SupplierFilter filter, CancellationToken ct) =>
        Respond(await suppliers.GetListAsync(filter, ct));

    /// <summary>Як таъминкунанда</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<SupplierDto>>> Get(int id, CancellationToken ct) =>
        Respond(await suppliers.GetAsync(id, ct));

    /// <summary>Таъминкунандаи нав</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<SupplierDto>>> Create(SaveSupplierDto dto, CancellationToken ct) =>
        Respond(await suppliers.CreateAsync(dto, ct));

    /// <summary>Иваз кардани таъминкунанда</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<SupplierDto>>> Update(int id, SaveSupplierDto dto, CancellationToken ct) =>
        Respond(await suppliers.UpdateAsync(id, dto, ct));

    /// <summary>Дафтари қарзи мо ба таъминкунанда</summary>
    [HttpGet("{id:int}/ledger")]
    public async Task<ActionResult<PagedResponse<LedgerEntryDto>>> GetLedger(int id, [FromQuery] PagedQuery page, CancellationToken ct) =>
        Respond(await ledger.GetLedgerAsync(id, page, ct));

    /// <summary>Мо қарзамонро медиҳем</summary>
    [HttpPost("{id:int}/payments")]
    public async Task<ActionResult<GenericResponse<LedgerResultDto>>> Pay(int id, LedgerPaymentInputDto dto, CancellationToken ct) =>
        Respond(await ledger.PayAsync(id, dto, ct));

    /// <summary>Ислоҳи қарз, масалан қарзи кӯҳна аз дафтар (танҳо Admin)</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/adjustments")]
    public async Task<ActionResult<GenericResponse<LedgerResultDto>>> Adjust(int id, LedgerAdjustmentInputDto dto, CancellationToken ct) =>
        Respond(await ledger.AdjustAsync(id, dto, ct));
}
