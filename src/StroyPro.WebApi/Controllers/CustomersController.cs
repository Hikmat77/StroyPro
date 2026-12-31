using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

[ApiVersion(1)]
public class CustomersController(ICustomerService customers) : ApiControllerBase
{
    /// <summary>Муштариён бо қарзашон</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CustomerDto>>> GetList([FromQuery] CustomerFilter filter, CancellationToken ct) =>
        Respond(await customers.GetListAsync(filter, ct));

    /// <summary>Қарздорон: мӯҳлати гузашта ва истиноди WhatsApp</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpGet("debtors")]
    public async Task<ActionResult<PagedResponse<DebtorDto>>> GetDebtors([FromQuery] DebtorFilter filter, CancellationToken ct) =>
        Respond(await customers.GetDebtorsAsync(filter, ct));

    /// <summary>Як муштарӣ</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<CustomerDto>>> Get(int id, CancellationToken ct) =>
        Respond(await customers.GetAsync(id, ct));

    /// <summary>Муштарии нав</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<CustomerDto>>> Create(SaveCustomerDto dto, CancellationToken ct) =>
        Respond(await customers.CreateAsync(dto, ct));

    /// <summary>Иваз кардани муштарӣ</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<CustomerDto>>> Update(int id, SaveCustomerDto dto, CancellationToken ct) =>
        Respond(await customers.UpdateAsync(id, dto, ct));

    /// <summary>Дафтари қарз: ҳамаи қарзҳо ва пардохтҳо</summary>
    [HttpGet("{id:int}/ledger")]
    public async Task<ActionResult<PagedResponse<LedgerEntryDto>>> GetLedger(int id, [FromQuery] PagedQuery page, CancellationToken ct) =>
        Respond(await customers.GetLedgerAsync(id, page, ct));

    /// <summary>Муштарӣ қарзашро медиҳад</summary>
    [HttpPost("{id:int}/payments")]
    public async Task<ActionResult<GenericResponse<LedgerResultDto>>> Pay(int id, LedgerPaymentInputDto dto, CancellationToken ct) =>
        Respond(await customers.PayAsync(id, dto, ct));

    /// <summary>Ислоҳи қарз, масалан қарзи кӯҳна аз дафтар (танҳо Admin)</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/adjustments")]
    public async Task<ActionResult<GenericResponse<LedgerResultDto>>> Adjust(int id, LedgerAdjustmentInputDto dto, CancellationToken ct) =>
        Respond(await customers.AdjustAsync(id, dto, ct));
}
