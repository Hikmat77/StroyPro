namespace StroyPro.Domain.Entities;

public class ExpenseCategory : INeverDeleted
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
