using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.Property(c => c.FullName).HasMaxLength(150);
        builder.Property(c => c.SearchName).HasMaxLength(200);
        builder.Property(c => c.Phone).HasMaxLength(20);
        builder.Property(c => c.Village).HasMaxLength(100);
        builder.Property(c => c.Note).HasMaxLength(500);
        builder.HasIndex(c => c.SearchName);
        builder.HasIndex(c => c.Phone);
    }
}

public class CustomerLedgerEntryConfiguration : IEntityTypeConfiguration<CustomerLedgerEntry>
{
    public void Configure(EntityTypeBuilder<CustomerLedgerEntry> builder)
    {
        builder.ToTable("customer_ledger_entries");
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.HasOne(e => e.Customer).WithMany(c => c.Ledger).HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Sale).WithMany().HasForeignKey(e => e.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.PaymentAccount).WithMany().HasForeignKey(e => e.PaymentAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.ClientId).IsUnique();
        builder.HasIndex(e => new { e.CustomerId, e.CreatedAt });
        builder.HasIndex(e => e.SaleId);
        builder.HasIndex(e => e.ShopDate);
    }
}
