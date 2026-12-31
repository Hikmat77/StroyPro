using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Rules;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Infrastructure.Data;

namespace Infrastructure.Services;

public class ExpenseService(
    AppDbContext db,
    IMapper mapper,
    VersionedCache cache,
    TransactionRunner transactions,
    MoneyGuard guard,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : IExpenseService
{
    public async Task<GenericResponse<IReadOnlyList<ExpenseCategoryDto>>> GetCategoriesAsync(bool includeInactive, CancellationToken ct)
    {
        var all = await cache.GetAsync(VersionedCache.ExpenseCategories, () => db.ExpenseCategories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ProjectTo<ExpenseCategoryDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct));
        return GenericResponse<IReadOnlyList<ExpenseCategoryDto>>.Ok(all.Where(c => includeInactive || c.IsActive).ToList());
    }

    public async Task<GenericResponse<ExpenseCategoryDto>> SaveCategoryAsync(int? id, SaveExpenseCategoryDto dto, CancellationToken ct)
    {
        var category = new ExpenseCategory();
        if (id is null)
            db.ExpenseCategories.Add(category);
        else
            category = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
                ?? throw BusinessException.NotFound("Намуди хароҷот ёфт нашуд");

        var name = dto.Name.Trim();
        if (await db.ExpenseCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != category.Id, ct))
            throw BusinessException.Conflict("Намуди хароҷот бо ин ном аллакай ҳаст");
        (category.Name, category.SortOrder, category.IsActive) = (name, dto.SortOrder, dto.IsActive);
        await db.SaveChangesAsync(ct);
        cache.Invalidate(VersionedCache.ExpenseCategories);
        return GenericResponse<ExpenseCategoryDto>.Ok(mapper.Map<ExpenseCategoryDto>(category), "Сабт шуд", id is null ? 201 : 200);
    }

    public async Task<GenericResponse<ExpenseDto>> CreateAsync(CreateExpenseDto dto, CancellationToken ct)
    {
        Check.ClientId(dto.ClientId);
        Check.PositiveMoney(dto.Amount, "Маблағ");
        var createdAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, time.GetUtcNow().UtcDateTime);
        var shopDate = ShopClock.ShopDate(createdAt);

        var (id, isNew) = await transactions.RunAsync(async () =>
        {
            var existing = await db.Expenses.Where(e => e.ClientId == dto.ClientId).Select(e => e.Id).FirstOrDefaultAsync(ct);
            if (existing != 0)
                return (existing, false);

            await guard.EnterDaysAsync(ct, shopDate);
            await guard.EnsureAccountsAsync([dto.PaymentAccountId], ct);
            if (!await db.ExpenseCategories.AnyAsync(c => c.Id == dto.ExpenseCategoryId, ct))
                throw new BusinessException("Намуди хароҷот ёфт нашуд");
            var expense = new Expense
            {
                ClientId = dto.ClientId,
                ExpenseCategoryId = dto.ExpenseCategoryId,
                PaymentAccountId = dto.PaymentAccountId,
                Amount = dto.Amount,
                ShopDate = shopDate,
                Note = dto.Note?.Trim(),
                UserId = currentUser.Id,
                CreatedAt = createdAt
            };
            db.Expenses.Add(expense);
            await db.SaveChangesAsync(ct);
            audit.Add("Create", nameof(Expense), expense.Id, null,
                new { expense.ExpenseCategoryId, expense.PaymentAccountId, expense.Amount, expense.ShopDate, expense.Note });
            return (expense.Id, true);
        }, ct);

        var result = await FindDtoAsync(id, ct);
        return isNew
            ? GenericResponse<ExpenseDto>.Ok(result, "Хароҷот сабт шуд", 201)
            : GenericResponse<ExpenseDto>.Ok(result, "Ин хароҷот пештар сабт шуда буд");
    }

    /// <summary>
    /// Отмена ошибочного расхода: из отчётов он уходит в своём дне, а деньги возвращаются сегодня,
    /// поэтому уже закрытая касса прошлого дня не меняется.
    /// </summary>
    public async Task<GenericResponse<ExpenseDto>> VoidAsync(int id, VoidDocumentDto dto, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var today = ShopClock.ShopDate(now);
        await transactions.RunAsync(async () =>
        {
            var shopDate = await db.Expenses.Where(e => e.Id == id).Select(e => (DateOnly?)e.ShopDate).FirstOrDefaultAsync(ct)
                ?? throw NotFound();
            await guard.EnterDaysAsync(ct, shopDate, today);
            var expense = await db.Expenses.FromSql($"SELECT * FROM expenses WHERE id = {id} FOR UPDATE").SingleAsync(ct);
            if (expense.Status == DocumentStatus.Voided)
                throw BusinessException.Conflict("Ин хароҷот аллакай бекор шудааст");
            expense.Status = DocumentStatus.Voided;
            expense.VoidReason = dto.Reason.Trim();
            expense.VoidedById = currentUser.Id;
            expense.VoidedAt = now;
            expense.VoidShopDate = today;
            audit.Add("Void", nameof(Expense), id, new { Status = DocumentStatus.Completed, expense.Amount, expense.PaymentAccountId },
                new { expense.Status, expense.VoidReason });
            return true;
        }, ct);
        return GenericResponse<ExpenseDto>.Ok(await FindDtoAsync(id, ct), "Хароҷот бекор шуд");
    }

    private async Task<ExpenseDto> FindDtoAsync(int id, CancellationToken ct) =>
        await db.Expenses.AsNoTracking().Where(e => e.Id == id)
            .ProjectTo<ExpenseDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Хароҷот ёфт нашуд");

    public async Task<PagedResponse<ExpenseDto>> GetListAsync(ExpenseFilter filter, CancellationToken ct)
    {
        var query = db.Expenses.AsNoTracking();
        if (filter.From is { } from)
            query = query.Where(e => e.ShopDate >= from);
        if (filter.To is { } to)
            query = query.Where(e => e.ShopDate <= to);
        if (filter.Status is { } status)
            query = query.Where(e => e.Status == status);
        if (filter.ExpenseCategoryId is { } categoryId)
            query = query.Where(e => e.ExpenseCategoryId == categoryId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<ExpenseDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<ExpenseDto>.Ok(items, total, filter);
    }
}
