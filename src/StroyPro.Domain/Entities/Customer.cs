namespace StroyPro.Domain.Entities;

public class Customer : INeverDeleted
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string SearchName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Village { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public List<CustomerLedgerEntry> Ledger { get; set; } = [];
}
