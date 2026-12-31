using Microsoft.EntityFrameworkCore;
using Application.Common;
using Application.DTOs;
using Application.Rules;
using Infrastructure.Data;

namespace Infrastructure.Services;

/// <summary>Общие шаги всех операций с деньгами.</summary>
public class MoneyGuard(AppDbContext db, TransactionRunner transactions)
{
    /// <summary>
    /// Первый шаг денежной операции. Пока она идёт, закрытие кассы и расчёт итогов этого дня ждут,
    /// поэтому касса никогда не считается по половине операции. Готовые итоги дня сбрасываются.
    /// </summary>
    public async Task EnterDaysAsync(CancellationToken ct, params DateOnly[] days)
    {
        foreach (var day in days.Distinct().Order())
        {
            await transactions.LockAsync(AppLock.ShopDay, day.DayNumber, shared: true, ct);
            await db.DailySummaries.Where(s => s.ShopDate == day).ExecuteDeleteAsync(ct);
        }
    }

    public Task LockDayExclusiveAsync(DateOnly day, CancellationToken ct) =>
        transactions.LockAsync(AppLock.ShopDay, day.DayNumber, shared: false, ct);

    public static void CheckAmounts(IEnumerable<PaymentInputDto> payments)
    {
        foreach (var payment in payments)
            Check.PositiveMoney(payment.Amount, "Маблағи пардохт");
    }

    public async Task EnsureAccountsAsync(IEnumerable<int> accountIds, CancellationToken ct)
    {
        var ids = accountIds.Distinct().ToArray();
        if (await db.PaymentAccounts.CountAsync(a => ids.Contains(a.Id), ct) != ids.Length)
            throw new BusinessException("Ҳисоби пардохт ёфт нашуд");
    }

    /// <summary>Деньги от покупателя (продажа, оплата долга): «Пули ака» здесь не подходит.</summary>
    public async Task EnsureCustomerAccountsAsync(IEnumerable<int> accountIds, CancellationToken ct)
    {
        var ids = accountIds.Distinct().ToArray();
        await EnsureAccountsAsync(ids, ct);
        var wrong = await db.PaymentAccounts.Where(a => ids.Contains(a.Id) && a.OutgoingOnly).Select(a => a.Name).FirstOrDefaultAsync(ct);
        if (wrong is not null)
            throw new BusinessException($"Ҳисоби «{wrong}» танҳо барои харид ва хароҷот аст, аз муштарӣ ба он пул гирифтан мумкин нест");
    }
}
