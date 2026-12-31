using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Domain.Entities;

namespace Infrastructure.Data.Configurations;

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        // Последняя защита: даже ошибка в коде не запишет продажу, где деньги не сходятся
        builder.ToTable("sales", t =>
        {
            t.HasCheckConstraint("ck_sales_total", "total = paid_total + debt_amount AND total >= 0");
            t.HasCheckConstraint("ck_sales_parts", "paid_total >= 0 AND debt_amount >= 0 AND discount >= 0");
            t.HasCheckConstraint("ck_sales_debt_customer", "debt_amount = 0 OR customer_id IS NOT NULL");
        });
        builder.Property(s => s.VoidReason).HasMaxLength(500);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Seller).WithMany().HasForeignKey(s => s.SellerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.ApprovedBy).WithMany().HasForeignKey(s => s.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.VoidedBy).WithMany().HasForeignKey(s => s.VoidedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.ClientId).IsUnique();
        builder.HasIndex(s => new { s.ShopDate, s.Number }).IsUnique();
        builder.HasIndex(s => new { s.SellerId, s.ShopDate });
        builder.HasIndex(s => s.CustomerId);
    }
}

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.ToTable("sale_items", t =>
            t.HasCheckConstraint("ck_sale_items_quantity", "quantity > 0 AND unit_price >= 0"));
        builder.Property(i => i.ProductName).HasMaxLength(200);
        builder.Property(i => i.Quantity).HasPrecision(14, 3);
        builder.Property(i => i.CostPrice).HasPrecision(14, Domain.Rules.Money.CostDecimals);
        builder.HasOne(i => i.Sale).WithMany(s => s.Items).HasForeignKey(i => i.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.SaleId);
        builder.HasIndex(i => i.ProductId);
    }
}

public class SalePaymentConfiguration : IEntityTypeConfiguration<SalePayment>
{
    public void Configure(EntityTypeBuilder<SalePayment> builder)
    {
        builder.ToTable("sale_payments", t => t.HasCheckConstraint("ck_sale_payments_amount", "amount <> 0"));
        builder.HasOne(p => p.Sale).WithMany(s => s.Payments).HasForeignKey(p => p.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.PaymentAccount).WithMany().HasForeignKey(p => p.PaymentAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.SaleId);
        builder.HasIndex(p => new { p.ShopDate, p.PaymentAccountId });
    }
}

public class DailyCounterConfiguration : IEntityTypeConfiguration<DailyCounter>
{
    public void Configure(EntityTypeBuilder<DailyCounter> builder)
    {
        builder.ToTable("daily_counters");
        builder.HasKey(c => c.ShopDate);
    }
}
