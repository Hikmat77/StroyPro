using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Application.Rules;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class DayCloseService(
    AppDbContext db,
    IMapper mapper,
    TransactionRunner transactions,
    MoneyGuard guard,
    CashCalculator cash,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : IDayCloseService
{
    private DateOnly Today => ShopClock.ShopDate(time.GetUtcNow().UtcDateTime);

    public async Task<GenericResponse<DayClosePreviewDto>> PreviewAsync(DateOnly? date, CancellationToken ct)
    {
        var day = date ?? Today;
        var opening = await cash.GetOpeningAsync(day, ct);
        var flow = await cash.GetFlowAsync(day, day, ct);
        var isClosed = await db.DayCloses.AnyAsync(d => d.ShopDate == day, ct);
        return GenericResponse<DayClosePreviewDto>.Ok(
            new DayClosePreviewDto(day, opening, flow, flow.Expected(opening), isClosed));
    }

    public async Task<GenericResponse<DayCloseDto>> CloseAsync(CreateDayCloseDto dto, CancellationToken ct)
    {
        Check.Money(dto.CountedCash, "Пули ҳисобшуда");
        var day = dto.ShopDate ?? Today;
        if (day > Today)
            throw new BusinessException("Рӯзи ояндаро пӯшидан мумкин нест");

        await transactions.RunAsync(async () =>
        {
            await LockAsync(day, ct);
            if (await db.DayCloses.AnyAsync(d => d.ShopDate == day, ct))
                throw BusinessException.Conflict("Кассаи ин рӯз аллакай пӯшида шудааст. Ислоҳро танҳо соҳиб карда метавонад");

            var close = new DayClose
            {
                ShopDate = day,
                Note = dto.Note?.Trim(),
                ClosedById = currentUser.Id,
                ClosedAt = time.GetUtcNow().UtcDateTime
            };
            await FillAsync(close, dto.CountedCash, ct);
            db.DayCloses.Add(close);
            await db.SaveChangesAsync(ct);
            audit.Add("Create", nameof(DayClose), close.Id, null, Snapshot(close));
            await UpdateNextAsync(day, ct);
            return true;
        }, ct);

        var result = await FindDtoAsync(day, ct);
        return GenericResponse<DayCloseDto>.Ok(result, result.Difference switch
        {
            0 => "Касса пӯшида шуд, ҳисоб дуруст аст",
            > 0 => $"Касса пӯшида шуд. Зиёдатӣ: {Money.Format(result.Difference)} сомонӣ",
            _ => $"Касса пӯшида шуд. Камомад: {Money.Format(-result.Difference)} сомонӣ"
        }, 201);
    }

    public async Task<GenericResponse<DayCloseDto>> CorrectAsync(DateOnly date, CorrectDayCloseDto dto, CancellationToken ct)
    {
        Check.Money(dto.CountedCash, "Пули ҳисобшуда");
        await transactions.RunAsync(async () =>
        {
            await LockAsync(date, ct);
            var close = await db.DayCloses.FirstOrDefaultAsync(d => d.ShopDate == date, ct) ?? throw NotFound();
            var old = Snapshot(close);
            await FillAsync(close, dto.CountedCash, ct); // заодно учитывает операции, пришедшие после закрытия
            close.Note = dto.Note.Trim();
            audit.Add("Correct", nameof(DayClose), close.Id, old, Snapshot(close));
            await db.SaveChangesAsync(ct);
            await UpdateNextAsync(date, ct);
            return true;
        }, ct);
        return GenericResponse<DayCloseDto>.Ok(await FindDtoAsync(date, ct), "Ислоҳ шуд");
    }

    public async Task<GenericResponse<DayCloseDto>> GetAsync(DateOnly date, CancellationToken ct) =>
        GenericResponse<DayCloseDto>.Ok(await FindDtoAsync(date, ct));

    public async Task<PagedResponse<DayCloseDto>> GetListAsync(DateRangeQuery filter, CancellationToken ct)
    {
        var query = db.DayCloses.AsNoTracking();
        if (filter.From is { } from)
            query = query.Where(d => d.ShopDate >= from);
        if (filter.To is { } to)
            query = query.Where(d => d.ShopDate <= to);
        var total = await query.CountAsync(ct);
        var page = await query.OrderByDescending(d => d.ShopDate)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<DayCloseDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        var items = new List<DayCloseDto>();
        foreach (var item in page)
            items.Add(await WithLateCashAsync(item, ct));
        return PagedResponse<DayCloseDto>.Ok(items, total, filter);
    }

    /// <summary>Закрытия идут по одному, а денежные операции этого дня должны закончиться.</summary>
    private async Task LockAsync(DateOnly day, CancellationToken ct)
    {
        await transactions.LockAsync(AppLock.DayClose, 0, shared: false, ct);
        await guard.LockDayExclusiveAsync(day, ct);
    }

    private async Task FillAsync(DayClose close, decimal countedCash, CancellationToken ct)
    {
        close.OpeningCash = await cash.GetOpeningAsync(close.ShopDate, ct);
        close.ExpectedCash = (await cash.GetFlowAsync(close.ShopDate, close.ShopDate, ct)).Expected(close.OpeningCash);
        close.CountedCash = countedCash;
        close.Difference = countedCash - close.ExpectedCash;
    }

    /// <summary>
    /// Следующее закрытие началось с насчитанной сегодня суммы. Если она изменилась, сдвигаем его начало;
    /// дальше цепочка не идёт, потому что насчитанные там деньги не меняются.
    /// </summary>
    private async Task UpdateNextAsync(DateOnly date, CancellationToken ct)
    {
        var next = await db.DayCloses.Where(d => d.ShopDate > date).OrderBy(d => d.ShopDate).FirstOrDefaultAsync(ct);
        if (next is null)
            return;
        var opening = await cash.GetOpeningAsync(next.ShopDate, ct);
        if (opening == next.OpeningCash)
            return;
        var old = Snapshot(next);
        next.ExpectedCash += opening - next.OpeningCash;
        next.OpeningCash = opening;
        next.Difference = next.CountedCash - next.ExpectedCash;
        audit.Add("OpeningChanged", nameof(DayClose), next.Id, old, Snapshot(next));
    }

    private static object Snapshot(DayClose d) =>
        new { d.ShopDate, d.OpeningCash, d.ExpectedCash, d.CountedCash, d.Difference, d.Note };

    private async Task<DayCloseDto> FindDtoAsync(DateOnly date, CancellationToken ct) =>
        await WithLateCashAsync(await db.DayCloses.AsNoTracking().Where(d => d.ShopDate == date)
            .ProjectTo<DayCloseDto>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct) ?? throw NotFound(), ct);

    private async Task<DayCloseDto> WithLateCashAsync(DayCloseDto close, CancellationToken ct)
    {
        var now = (await cash.GetFlowAsync(close.ShopDate, close.ShopDate, ct)).Expected(close.OpeningCash);
        return close with { LateCash = now - close.ExpectedCash };
    }

    private static BusinessException NotFound() => BusinessException.NotFound("Кассаи ин рӯз ҳанӯз пӯшида нашудааст");
}
