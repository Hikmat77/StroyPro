namespace Domain.Entities;

/// <summary>Куда приходят и откуда уходят деньги: «Нақд», «Alif», «DC», «Дигар», «Пули ака».</summary>
public class PaymentAccount : INeverDeleted
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsCash { get; set; }
    /// <summary>
    /// Только расходы магазина («Пули ака»): деньги, которые ака уже взял из кассы или принёс свои.
    /// Покупатель на такой счёт платить не может.
    /// </summary>
    public bool OutgoingOnly { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
