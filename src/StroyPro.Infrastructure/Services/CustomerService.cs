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

public class CustomerService(
    AppDbContext db,
    TransactionRunner transactions,
    MoneyGuard guard,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : ICustomerService
{
    public async Task<PagedResponse<CustomerDto>> GetListAsync(CustomerFilter filter, CancellationToken ct)
    {
        var customers = db.Customers.AsNoTracking();
        if (filter.IsActive is { } active)
            customers = customers.Where(c => c.IsActive == active);
        foreach (var word in SearchText.Words(filter.Search))
            customers = customers.Where(c => c.SearchName.Contains(word) || c.Phone!.Contains(word));

        var query = WithBalance(customers);
        if (filter.HasDebt is { } hasDebt)
            query = hasDebt ? query.Where(c => c.Balance > 0) : query.Where(c => c.Balance <= 0);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(c => c.FullName).ThenBy(c => c.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ToListAsync(ct);
        return PagedResponse<CustomerDto>.Ok(items.ConvertAll(ToDto), total, filter);
    }

    public async Task<GenericResponse<CustomerDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<CustomerDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<GenericResponse<CustomerDto>> CreateAsync(SaveCustomerDto dto, CancellationToken ct)
    {
        var customer = new Customer { CreatedAt = time.GetUtcNow().UtcDateTime };
        await ApplyAsync(customer, dto, ct);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return GenericResponse<CustomerDto>.Ok(await FindDtoAsync(customer.Id, ct), "Муштарӣ илова шуд", 201);
    }

    public async Task<GenericResponse<CustomerDto>> UpdateAsync(int id, SaveCustomerDto dto, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NotFound();
        if (customer.IsActive && !dto.IsActive && await BalanceAsync(id, ct) != 0)
            throw BusinessException.Conflict("Муштариро хомӯш кардан мумкин нест: ҳисобаш сифр нест");
        await ApplyAsync(customer, dto, ct);
        await db.SaveChangesAsync(ct);
        return GenericResponse<CustomerDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    public async Task<PagedResponse<DebtorDto>> GetDebtorsAsync(DebtorFilter filter, CancellationToken ct)
    {
        var today = ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);
        var debtors = await db.Customers.AsNoTracking()
            .Where(c => c.Ledger.Sum(e => e.Amount) > 0)
            .Select(c => new
            {
                c.Id, c.FullName, c.Phone, c.Village,
                Entries = c.Ledger.Select(e => new DebtEntry(
                    e.Amount, e.SaleId, e.Type == CustomerLedgerType.DebtVoid, e.DueDate, e.CreatedAt)).ToList()
            })
            .ToListAsync(ct);

        var all = debtors.Select(c =>
            {
                var state = DebtAging.Calculate(c.Entries, today);
                return new DebtorDto(c.Id, c.FullName, c.Phone, c.Village, state.Balance, state.LastDebtAt,
                    state.Overdue, state.OverdueSince,
                    state.OverdueSince is { } since ? today.DayNumber - since.DayNumber : 0,
                    state.NextDueDate,
                    WhatsAppReminder.Link(c.Phone, c.FullName, state.Balance, state.OverdueSince ?? state.NextDueDate));
            })
            .Where(d => !filter.OverdueOnly || d.OverdueAmount > 0)
            .OrderByDescending(d => d.DaysOverdue).ThenByDescending(d => d.Balance).ThenBy(d => d.Id)
            .ToList();
        var page = all.Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToList();
        return PagedResponse<DebtorDto>.Ok(page, all.Count, filter);
    }

    public async Task<PagedResponse<LedgerEntryDto>> GetLedgerAsync(int id, PagedQuery page, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == id, ct))
            throw NotFound();
        var entries = db.CustomerLedger.AsNoTracking().Where(e => e.CustomerId == id);
        var total = await entries.CountAsync(ct);
        var items = await entries.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((page.PageNumber - 1) * page.PageSize).Take(page.PageSize)
            .Select(e => new LedgerEntryDto(e.Id, e.Type.ToString(), e.Amount,
                db.CustomerLedger.Where(x => x.CustomerId == id
                    && (x.CreatedAt < e.CreatedAt || (x.CreatedAt == e.CreatedAt && x.Id <= e.Id))).Sum(x => x.Amount),
                e.SaleId, e.PaymentAccount!.Name, e.DueDate, e.Note, e.User.FullName, e.CreatedAt))
            .ToListAsync(ct);
        return PagedResponse<LedgerEntryDto>.Ok(items, total, page);
    }

    public Task<GenericResponse<LedgerResultDto>> PayAsync(int id, LedgerPaymentInputDto dto, CancellationToken ct)
    {
        Check.PositiveMoney(dto.Amount, "Маблағ");
        var entry = new CustomerLedgerEntry
        {
            CustomerId = id,
            Type = CustomerLedgerType.Payment,
            Amount = -dto.Amount,
            PaymentAccountId = dto.PaymentAccountId,
            ClientId = dto.ClientId,
            Note = dto.Note?.Trim(),
            CreatedAt = ShopClock.ResolveCreatedAt(dto.CreatedAt, time.GetUtcNow().UtcDateTime)
        };
        return AddEntryAsync(entry, "Payment", "Пардохт қабул шуд", async balance =>
        {
            await guard.EnsureAccountsAsync([dto.PaymentAccountId], ct);
            if (dto.Amount > balance && !dto.ConfirmOverpayment)
                throw BusinessException.Conflict(
                    $"Маблағ аз қарз зиёд аст (қарз: {Money.Format(Math.Max(balance, 0))} сомонӣ). Агар дуруст бошад, тасдиқ кунед");
        }, ct);
    }

    public Task<GenericResponse<LedgerResultDto>> AdjustAsync(int id, LedgerAdjustmentInputDto dto, CancellationToken ct)
    {
        Check.PositiveMoney(Math.Abs(dto.Amount), "Маблағ");
        var entry = new CustomerLedgerEntry
        {
            CustomerId = id,
            Type = CustomerLedgerType.Adjustment,
            Amount = dto.Amount,
            DueDate = dto.Amount > 0 ? dto.DueDate : null,
            ClientId = dto.ClientId,
            Note = dto.Note.Trim(),
            CreatedAt = time.GetUtcNow().UtcDateTime
        };
        return AddEntryAsync(entry, "DebtAdjust", "Қарз ислоҳ шуд", _ => Task.CompletedTask, ct);
    }

    /// <summary>
    /// Клиент заблокирован на время записи: две одновременные оплаты не смогут вместе превысить долг.
    /// </summary>
    private async Task<GenericResponse<LedgerResultDto>> AddEntryAsync(CustomerLedgerEntry entry, string action,
        string message, Func<decimal, Task> checkBalance, CancellationToken ct)
    {
        Check.ClientId(entry.ClientId!.Value);
        entry.UserId = currentUser.Id;
        entry.ShopDate = ShopClock.ShopDate(entry.CreatedAt);

        return await transactions.RunAsync(async () =>
        {
            entry.Id = 0; // повтор после конфликта добавляет запись заново
            await guard.EnterDaysAsync(ct, entry.ShopDate);
            await transactions.LockAsync(AppLock.Customer, entry.CustomerId, shared: false, ct);

            var existing = await db.CustomerLedger.AsNoTracking().FirstOrDefaultAsync(e => e.ClientId == entry.ClientId, ct);
            if (existing is not null)
                return GenericResponse<LedgerResultDto>.Ok(new LedgerResultDto(existing.Id, existing.Amount,
                    await BalanceAsync(existing.CustomerId, ct)), "Ин амал пештар сабт шуда буд");

            if (!await db.Customers.AnyAsync(c => c.Id == entry.CustomerId, ct))
                throw NotFound();
            var balance = await BalanceAsync(entry.CustomerId, ct);
            await checkBalance(balance);

            db.CustomerLedger.Add(entry);
            await db.SaveChangesAsync(ct);
            audit.Add(action, nameof(Customer), entry.CustomerId, new { Balance = balance },
                new { entry.Amount, Balance = balance + entry.Amount, entry.PaymentAccountId, entry.Note });
            return GenericResponse<LedgerResultDto>.Ok(
                new LedgerResultDto(entry.Id, entry.Amount, balance + entry.Amount), message, 201);
        }, ct);
    }

    private Task<decimal> BalanceAsync(int id, CancellationToken ct) =>
        db.CustomerLedger.Where(e => e.CustomerId == id).SumAsync(e => e.Amount, ct);

    private async Task ApplyAsync(Customer customer, SaveCustomerDto dto, CancellationToken ct)
    {
        var phone = string.IsNullOrWhiteSpace(dto.Phone)
            ? null
            : PhoneNumber.Normalize(dto.Phone) ?? throw new BusinessException(Msg.BadPhone);
        if (phone is not null && phone != customer.Phone)
        {
            var other = await db.Customers.Where(c => c.Phone == phone && c.Id != customer.Id)
                .Select(c => c.FullName).FirstOrDefaultAsync(ct);
            if (other is not null)
                throw BusinessException.Conflict($"Ин рақам аллакай аз они муштарӣ «{other}» аст");
        }
        customer.FullName = dto.FullName.Trim();
        customer.Phone = phone;
        customer.Village = dto.Village?.Trim();
        customer.Note = dto.Note?.Trim();
        customer.IsActive = dto.IsActive;
        // Одинаковых имён много, поэтому ищем и по селу
        var search = SearchText.Normalize($"{dto.FullName} {dto.Village}");
        customer.SearchName = search.Length > 200 ? search[..200] : search;
    }

    private sealed class Row
    {
        public int Id { get; init; }
        public required string FullName { get; init; }
        public string? Phone { get; init; }
        public string? Village { get; init; }
        public string? Note { get; init; }
        public bool IsActive { get; init; }
        public decimal Balance { get; init; }
    }

    private static IQueryable<Row> WithBalance(IQueryable<Customer> customers) => customers.Select(c => new Row
    {
        Id = c.Id, FullName = c.FullName, Phone = c.Phone, Village = c.Village, Note = c.Note, IsActive = c.IsActive,
        Balance = c.Ledger.Sum(e => e.Amount)
    });

    private static CustomerDto ToDto(Row c) => new(c.Id, c.FullName, c.Phone, c.Village, c.Note, c.IsActive, c.Balance);

    private async Task<CustomerDto> FindDtoAsync(int id, CancellationToken ct) =>
        ToDto(await WithBalance(db.Customers.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(ct) ?? throw NotFound());

    private static BusinessException NotFound() => BusinessException.NotFound("Муштарӣ ёфт нашуд");
}
