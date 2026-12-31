using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Domain.Entities;

namespace Infrastructure.Data.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("suppliers");
        builder.Property(s => s.Name).HasMaxLength(150);
        builder.Property(s => s.SearchName).HasMaxLength(200);
        builder.Property(s => s.Phone).HasMaxLength(20);
        builder.Property(s => s.Market).HasMaxLength(100);
        builder.Property(s => s.Note).HasMaxLength(500);
        builder.HasIndex(s => s.SearchName);
    }
}

public class SupplierLedgerEntryConfiguration : IEntityTypeConfiguration<SupplierLedgerEntry>
{
    public void Configure(EntityTypeBuilder<SupplierLedgerEntry> builder)
    {
        builder.ToTable("supplier_ledger_entries");
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.HasOne(e => e.Supplier).WithMany(s => s.Ledger).HasForeignKey(e => e.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Purchase).WithMany().HasForeignKey(e => e.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.PaymentAccount).WithMany().HasForeignKey(e => e.PaymentAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.ClientId).IsUnique();
        builder.HasIndex(e => new { e.SupplierId, e.CreatedAt });
        builder.HasIndex(e => e.PurchaseId);
        builder.HasIndex(e => e.ShopDate);
    }
}

public class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.ToTable("purchases", t =>
        {
            t.HasCheckConstraint("ck_purchases_total", "total = paid_total + debt_amount AND paid_total >= 0 AND debt_amount >= 0");
            t.HasCheckConstraint("ck_purchases_debt_supplier", "debt_amount = 0 OR supplier_id IS NOT NULL");
        });
        builder.Property(p => p.Note).HasMaxLength(500);
        builder.Property(p => p.VoidReason).HasMaxLength(500);
        builder.HasOne(p => p.VoidedBy).WithMany().HasForeignKey(p => p.VoidedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.ShoppingTrip).WithMany().HasForeignKey(p => p.ShoppingTripId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.ClientId).IsUnique();
        builder.HasIndex(p => p.SupplierId);
        builder.HasIndex(p => p.ShopDate);
    }
}

public class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> builder)
    {
        builder.ToTable("purchase_items", t =>
            t.HasCheckConstraint("ck_purchase_items_quantity", "quantity > 0 AND unit_cost >= 0"));
        builder.Property(i => i.Quantity).HasPrecision(14, 3);
        builder.HasOne(i => i.Purchase).WithMany(p => p.Items).HasForeignKey(i => i.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.PurchaseId);
        builder.HasIndex(i => i.ProductId);
    }
}

public class PurchasePaymentConfiguration : IEntityTypeConfiguration<PurchasePayment>
{
    public void Configure(EntityTypeBuilder<PurchasePayment> builder)
    {
        builder.ToTable("purchase_payments", t => t.HasCheckConstraint("ck_purchase_payments_amount", "amount <> 0"));
        builder.HasOne(p => p.Purchase).WithMany(p => p.Payments).HasForeignKey(p => p.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.PaymentAccount).WithMany().HasForeignKey(p => p.PaymentAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.PurchaseId);
        builder.HasIndex(p => new { p.ShopDate, p.PaymentAccountId });
    }
}
