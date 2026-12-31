namespace StroyPro.Domain.Entities;

public class Expense : IAppendOnly
{
    public int Id { get; set; }
    public Guid ClientId { get; set; }
    public int ExpenseCategoryId { get; set; }
    public ExpenseCategory ExpenseCategory { get; set; } = null!;
    public int PaymentAccountId { get; set; }
    public PaymentAccount PaymentAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateOnly ShopDate { get; set; }
    public string? Note { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
