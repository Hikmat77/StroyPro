using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Domain.Entities;

namespace Infrastructure.Data.Configurations;

public class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.ToTable("expense_categories");
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.HasIndex(c => c.Name).IsUnique();
    }
}

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses", t =>
        {
            t.HasCheckConstraint("ck_expenses_amount", "amount > 0");
            // Без дня отмены деньги не вернулись бы в кассу
            t.HasCheckConstraint("ck_expenses_void", "(status = 'Voided') = (void_shop_date IS NOT NULL)");
        });
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.VoidReason).HasMaxLength(500);
        builder.HasOne(e => e.VoidedBy).WithMany().HasForeignKey(e => e.VoidedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.VoidShopDate);
        builder.HasOne(e => e.ExpenseCategory).WithMany().HasForeignKey(e => e.ExpenseCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.PaymentAccount).WithMany().HasForeignKey(e => e.PaymentAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.ClientId).IsUnique();
        builder.HasIndex(e => new { e.ShopDate, e.ExpenseCategoryId });
    }
}

public class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.ToTable("cash_movements", t => t.HasCheckConstraint("ck_cash_movements_amount", "amount > 0"));
        builder.Property(m => m.Note).HasMaxLength(500);
        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => m.ClientId).IsUnique();
        builder.HasIndex(m => m.ShopDate);
    }
}

public class DayCloseConfiguration : IEntityTypeConfiguration<DayClose>
{
    public void Configure(EntityTypeBuilder<DayClose> builder)
    {
        builder.ToTable("day_closes", t =>
            t.HasCheckConstraint("ck_day_closes_difference", "difference = counted_cash - expected_cash"));
        builder.Property(d => d.Note).HasMaxLength(500);
        builder.HasOne(d => d.ClosedBy).WithMany().HasForeignKey(d => d.ClosedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.ShopDate).IsUnique();
    }
}

public class DailySummaryConfiguration : IEntityTypeConfiguration<DailySummary>
{
    public void Configure(EntityTypeBuilder<DailySummary> builder)
    {
        builder.ToTable("daily_summaries");
        builder.HasKey(s => s.ShopDate);
    }
}
