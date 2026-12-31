using StroyPro.Application.Common;
using StroyPro.Domain.Rules;

namespace StroyPro.Application.Rules;

public record SaleLine(decimal Quantity, decimal UnitPrice, decimal ListPrice, decimal MinPrice);

/// <param name="Subtotal">Сумма по прайсу.</param>
/// <param name="Total">Сколько покупатель должен заплатить (после торга и скидки).</param>
/// <param name="MinTotal">Ниже этой суммы нужно разрешение мудира.</param>
public record SaleTotals(decimal Subtotal, decimal Total, decimal MinTotal, decimal PaidTotal, decimal DebtAmount)
{
    public bool NeedsApproval => Total < MinTotal;
}

/// <summary>Вся арифметика продажи в одном месте, без базы данных.</summary>
public static class SaleCalculator
{
    public static SaleTotals Calculate(IReadOnlyCollection<SaleLine> lines, decimal discount,
        IReadOnlyCollection<decimal> payments, decimal debt)
    {
        if (lines.Count == 0)
            throw new BusinessException("Ҳадди ақал як мол илова кунед");
        foreach (var line in lines)
        {
            Check.Quantity(line.Quantity);
            Check.Money(line.UnitPrice, "Нарх");
        }
        Check.Money(discount, "Тахфиф");
        foreach (var payment in payments)
            Check.PositiveMoney(payment, "Маблағи пардохт");
        Check.Money(debt, "Қарз");

        var total = lines.Sum(l => Money.Line(l.Quantity, l.UnitPrice)) - discount;
        if (total < 0)
            throw new BusinessException("Тахфиф аз маблағи фурӯш зиёд аст");

        var paid = payments.Sum();
        if (paid + debt != total)
            throw new BusinessException(
                $"Пардохт ва қарз ({paid + debt:0.00}) бояд ба маблағи умумӣ ({total:0.00}) баробар бошад");

        return new SaleTotals(
            lines.Sum(l => Money.Line(l.Quantity, l.ListPrice)),
            total,
            lines.Sum(l => Money.Line(l.Quantity, l.MinPrice)),
            paid,
            debt);
    }
}
