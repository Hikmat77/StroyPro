using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Domain.Entities;

namespace Infrastructure.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.HasIndex(c => c.Name).IsUnique();
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public const string CodeSequence = "product_code_seq";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
            t.HasCheckConstraint("ck_products_prices", "sale_price >= 0 AND min_price >= 0 AND average_cost >= 0"));
        builder.Property(p => p.Code).HasMaxLength(30);
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.SearchName).HasMaxLength(240);
        builder.Property(p => p.AverageCost).HasPrecision(14, Domain.Rules.Money.CostDecimals);
        builder.Property(p => p.Quantity).HasPrecision(14, 3);
        builder.Property(p => p.MinStock).HasPrecision(14, 3);
        builder.Property(p => p.Version).HasColumnName("xmin").IsRowVersion();
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.SearchName);
        builder.HasIndex(p => p.CategoryId);
        builder.HasIndex(p => p.UpdatedAt);
    }
}

public class PriceHistoryConfiguration : IEntityTypeConfiguration<PriceHistory>
{
    public void Configure(EntityTypeBuilder<PriceHistory> builder)
    {
        builder.ToTable("price_histories");
        builder.HasOne(h => h.Product).WithMany().HasForeignKey(h => h.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(h => h.ChangedBy).WithMany().HasForeignKey(h => h.ChangedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(h => new { h.ProductId, h.ChangedAt });
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");
        builder.Property(m => m.Quantity).HasPrecision(14, 3);
        builder.Property(m => m.UnitCost).HasPrecision(14, Domain.Rules.Money.CostDecimals);
        builder.Property(m => m.Note).HasMaxLength(500);
        builder.HasOne(m => m.Product).WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.ProductId, m.CreatedAt });
        builder.HasIndex(m => new { m.RefType, m.RefId });
        builder.HasIndex(m => m.CreatedAt);
    }
}

public class PaymentAccountConfiguration : IEntityTypeConfiguration<PaymentAccount>
{
    public void Configure(EntityTypeBuilder<PaymentAccount> builder)
    {
        // Деньги вне кассы не могут быть одновременно наличными в кассе: иначе они вычлись бы дважды
        builder.ToTable("payment_accounts", t => t.HasCheckConstraint("ck_payment_accounts_outgoing", "NOT (is_cash AND outgoing_only)"));
        builder.Property(a => a.Name).HasMaxLength(50);
        builder.HasIndex(a => a.Name).IsUnique();
    }
}
