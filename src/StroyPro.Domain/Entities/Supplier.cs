namespace StroyPro.Domain.Entities;

public class Supplier : INeverDeleted
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SearchName { get; set; } = "";
    public string? Phone { get; set; }
    /// <summary>Базар в Душанбе.</summary>
    public string? Market { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public List<SupplierLedgerEntry> Ledger { get; set; } = [];
}
