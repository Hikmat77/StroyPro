namespace StroyPro.Application.Rules;

/// <param name="DocumentId">Продажа или приход, к которому относится запись.</param>
/// <param name="IsVoid">Отмена документа: гасит долг именно этого документа.</param>
public record DebtEntry(decimal Amount, int? DocumentId, bool IsVoid, DateOnly? DueDate, DateTime CreatedAt);

/// <param name="Overdue">Часть долга, срок которой уже прошёл.</param>
/// <param name="OverdueSince">Самый ранний пропущенный срок.</param>
/// <param name="NextDueDate">Ближайший срок, который ещё не прошёл.</param>
public record DebtState(decimal Balance, decimal Overdue, DateOnly? OverdueSince, DateOnly? NextDueDate, DateTime? LastDebtAt);

/// <summary>
/// Что именно просрочено. Оплаты гасят сначала самый старый долг, как считают в тетради.
/// </summary>
public static class DebtAging
{
    private sealed class OpenDebt(DebtEntry entry)
    {
        public DebtEntry Entry { get; } = entry;
        public decimal Left { get; set; } = entry.Amount;
    }

    public static DebtState Calculate(IEnumerable<DebtEntry> entries, DateOnly today)
    {
        var all = entries.OrderBy(e => e.CreatedAt).ToList();
        var debts = all.Where(e => e.Amount > 0).Select(e => new OpenDebt(e)).ToList();
        var credit = 0m;

        foreach (var entry in all.Where(e => e.Amount < 0))
        {
            var amount = -entry.Amount;
            var own = entry.IsVoid ? debts.Find(d => d.Entry.DocumentId == entry.DocumentId) : null;
            if (own is not null)
                amount -= Reduce(own, amount);
            credit += amount;
        }
        foreach (var debt in debts)
            credit -= Reduce(debt, credit);

        var open = debts.Where(d => d.Left > 0).ToList();
        var overdue = open.Where(d => d.Entry.DueDate < today).ToList();
        return new DebtState(
            all.Sum(e => e.Amount),
            overdue.Sum(d => d.Left),
            overdue.Min(d => d.Entry.DueDate),
            open.Where(d => d.Entry.DueDate >= today).Min(d => d.Entry.DueDate),
            open.Count == 0 ? null : open.Max(d => d.Entry.CreatedAt));
    }

    private static decimal Reduce(OpenDebt debt, decimal amount)
    {
        var part = Math.Min(debt.Left, amount);
        debt.Left -= part;
        return part;
    }
}
