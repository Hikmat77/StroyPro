using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;

namespace WebApi.Controllers;

[ApiVersion(1)]
[Authorize(Roles = Roles.AdminOrManager)]
public class ExpensesController(IExpenseService expenses) : ApiControllerBase
{
    /// <summary>Хароҷот: роҳкиро, иҷора, музд…</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<ExpenseDto>>> Create(CreateExpenseDto dto, CancellationToken ct) =>
        Respond(await expenses.CreateAsync(dto, ct));

    /// <summary>Рӯйхати хароҷот</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ExpenseDto>>> GetList([FromQuery] ExpenseFilter filter, CancellationToken ct) =>
        Respond(await expenses.GetListAsync(filter, ct));

    /// <summary>Бекор кардани хароҷоти хато (сабаб ҳатмист)</summary>
    [HttpPost("{id:int}/void")]
    public async Task<ActionResult<GenericResponse<ExpenseDto>>> Void(int id, VoidDocumentDto dto, CancellationToken ct) =>
        Respond(await expenses.VoidAsync(id, dto, ct));

    /// <summary>Намудҳои хароҷот</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<GenericResponse<IReadOnlyList<ExpenseCategoryDto>>>> GetCategories(bool includeInactive, CancellationToken ct) =>
        Respond(await expenses.GetCategoriesAsync(includeInactive, ct));

    /// <summary>Намуди нав</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("categories")]
    public async Task<ActionResult<GenericResponse<ExpenseCategoryDto>>> CreateCategory(SaveExpenseCategoryDto dto, CancellationToken ct) =>
        Respond(await expenses.SaveCategoryAsync(null, dto, ct));

    /// <summary>Иваз кардани намуд</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("categories/{id:int}")]
    public async Task<ActionResult<GenericResponse<ExpenseCategoryDto>>> UpdateCategory(int id, SaveExpenseCategoryDto dto, CancellationToken ct) =>
        Respond(await expenses.SaveCategoryAsync(id, dto, ct));
}
