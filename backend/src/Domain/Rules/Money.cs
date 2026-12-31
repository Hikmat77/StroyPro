namespace Domain.Rules;

/// <summary>Единственное место, где округляются деньги.</summary>
public static class Money
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Себестоимость одной штуки: 4 знака. Гайка стоит 0.135 сомони, и округление до дирама исказило бы прибыль.
    /// Суммы (строки, итоги, прибыль) всё равно округляются до дирама.
    /// </summary>
    public static decimal RoundCost(decimal cost) => Math.Round(cost, CostDecimals, MidpointRounding.AwayFromZero);

    public const int CostDecimals = 4;

    /// <summary>Стоимость строки: количество × цена, до дирама.</summary>
    public static decimal Line(decimal quantity, decimal price) => Round(quantity * price);

    /// <summary>«1 250» или «1 250.50» — как показываем человеку.</summary>
    public static string Format(decimal amount) =>
        Round(amount).ToString(amount == Math.Truncate(amount) ? "#,0" : "#,0.00", DisplayFormat);

    private static readonly System.Globalization.NumberFormatInfo DisplayFormat =
        new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "." };

    /// <summary>Сумма уже записана не точнее дирама (иначе БД молча её округлит).</summary>
    public static bool IsExact(decimal amount) => Round(amount) == amount;
}
