namespace StroyPro.Domain.Entities;

/// <summary>Куда приходят деньги: «Нақд», «Alif», «DC», «Дигар».</summary>
public class PaymentAccount : INeverDeleted
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsCash { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
