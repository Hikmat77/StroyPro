namespace StroyPro.Domain.Rules;

/// <summary>Единственное место, где округляются деньги.</summary>
public static class Money
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>Стоимость строки: количество × цена, до дирама.</summary>
    public static decimal Line(decimal quantity, decimal price) => Round(quantity * price);

    /// <summary>Сумма уже записана не точнее дирама (иначе БД молча её округлит).</summary>
    public static bool IsExact(decimal amount) => Round(amount) == amount;
}
