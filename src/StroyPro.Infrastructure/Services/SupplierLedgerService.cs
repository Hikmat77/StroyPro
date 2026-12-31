using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class SupplierLedgerService(
    AppDbContext db,
    TransactionRunner transactions,
    MoneyGuard guard,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : ISupplierLedgerService
{
    public async Task<PagedResponse<LedgerEntryDto>> GetLedgerAsync(int id, PagedQuery page, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == id, ct))
            throw NotFound();
        var entries = db.SupplierLedger.AsNoTracking().Where(e => e.SupplierId == id);
        var total = await entries.CountAsync(ct);
        var items = await entries.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((page.PageNumber - 1) * page.PageSize).Take(page.PageSize)
            .Select(e => new LedgerEntryDto(e.Id, e.Type.ToString(), e.Amount,
                db.SupplierLedger.Where(x => x.SupplierId == id
                    && (x.CreatedAt < e.CreatedAt || (x.CreatedAt == e.CreatedAt && x.Id <= e.Id))).Sum(x => x.Amount),
                e.PurchaseId, e.PaymentAccount!.Name, e.DueDate, e.Note, e.User.FullName, e.CreatedAt))
            .ToListAsync(ct);
        return PagedResponse<LedgerEntryDto>.Ok(items, total, page);
    }

    public Task<GenericResponse<LedgerResultDto>> PayAsync(int id, LedgerPaymentInputDto dto, CancellationToken ct)
    {
        Check.PositiveMoney(dto.Amount, "Маблағ");
        var entry = new SupplierLedgerEntry
        {
            SupplierId = id,
            Type = SupplierLedgerType.Payment,
            Amount = -dto.Amount,
            PaymentAccountId = dto.PaymentAccountId,
            ClientId = dto.ClientId,
            Note = dto.Note?.Trim(),
            CreatedAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, time.GetUtcNow().UtcDateTime)
        };
        return AddEntryAsync(entry, "Payment", "Пардохт ба таъминкунанда сабт шуд", async balance =>
        {
            await guard.EnsureAccountsAsync([dto.PaymentAccountId], ct);
            if (dto.Amount > balance && !dto.ConfirmOverpayment)
                throw BusinessException.Conflict(
                    $"Маблағ аз қарзи мо зиёд аст (қарз: {Money.Format(Math.Max(balance, 0))} сомонӣ). Агар дуруст бошад, тасдиқ кунед");
        }, ct);
    }

    public Task<GenericResponse<LedgerResultDto>> AdjustAsync(int id, LedgerAdjustmentInputDto dto, CancellationToken ct)
    {
        Check.PositiveMoney(Math.Abs(dto.Amount), "Маблағ");
        var entry = new SupplierLedgerEntry
        {
            SupplierId = id,
            Type = SupplierLedgerType.Adjustment,
            Amount = dto.Amount,
            DueDate = dto.Amount > 0 ? dto.DueDate : null,
            ClientId = dto.ClientId,
            Note = dto.Note.Trim(),
            CreatedAt = time.GetUtcNow().UtcDateTime
        };
        return AddEntryAsync(entry, "DebtAdjust", "Қарз ислоҳ шуд", _ => Task.CompletedTask, ct);
    }

    private async Task<GenericResponse<LedgerResultDto>> AddEntryAsync(SupplierLedgerEntry entry, string action,
        string message, Func<decimal, Task> checkBalance, CancellationToken ct)
    {
        Check.ClientId(entry.ClientId!.Value);
        entry.UserId = currentUser.Id;
        entry.ShopDate = ShopClock.ShopDate(entry.CreatedAt);

        return await transactions.RunAsync(async () =>
        {
            entry.Id = 0; // повтор после конфликта добавляет запись заново
            await guard.EnterDaysAsync(ct, entry.ShopDate);
            await transactions.LockAsync(AppLock.Supplier, entry.SupplierId, shared: false, ct);

            var existing = await db.SupplierLedger.AsNoTracking().FirstOrDefaultAsync(e => e.ClientId == entry.ClientId, ct);
            if (existing is not null)
                return GenericResponse<LedgerResultDto>.Ok(new LedgerResultDto(existing.Id, existing.Amount,
                    await BalanceAsync(existing.SupplierId, ct)), "Ин амал пештар сабт шуда буд");

            if (!await db.Suppliers.AnyAsync(s => s.Id == entry.SupplierId, ct))
                throw NotFound();
            var balance = await BalanceAsync(entry.SupplierId, ct);
            await checkBalance(balance);

            db.SupplierLedger.Add(entry);
            await db.SaveChangesAsync(ct);
            audit.Add(action, nameof(Supplier), entry.SupplierId, new { Balance = balance },
                new { entry.Amount, Balance = balance + entry.Amount, entry.PaymentAccountId, entry.Note });
            return GenericResponse<LedgerResultDto>.Ok(
                new LedgerResultDto(entry.Id, entry.Amount, balance + entry.Amount), message, 201);
        }, ct);
    }

    private Task<decimal> BalanceAsync(int id, CancellationToken ct) =>
        db.SupplierLedger.Where(e => e.SupplierId == id).SumAsync(e => e.Amount, ct);

    private static BusinessException NotFound() => BusinessException.NotFound("Таъминкунанда ёфт нашуд");
}
