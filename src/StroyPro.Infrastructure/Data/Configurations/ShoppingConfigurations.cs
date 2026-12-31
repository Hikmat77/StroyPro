using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Data.Configurations;

public class ProductRequestConfiguration : IEntityTypeConfiguration<ProductRequest>
{
    public void Configure(EntityTypeBuilder<ProductRequest> builder)
    {
        builder.ToTable("product_requests");
        builder.Property(r => r.Text).HasMaxLength(200);
        builder.Property(r => r.CustomerPhone).HasMaxLength(20);
        builder.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CreatedBy).WithMany().HasForeignKey(r => r.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.Status, r.AskCount });
        builder.HasIndex(r => r.ProductId);
    }
}

public class ShoppingTripConfiguration : IEntityTypeConfiguration<ShoppingTrip>
{
    public void Configure(EntityTypeBuilder<ShoppingTrip> builder)
    {
        builder.ToTable("shopping_trips");
        builder.Property(t => t.Title).HasMaxLength(150);
        builder.HasOne(t => t.CreatedBy).WithMany().HasForeignKey(t => t.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => t.PlannedDate);
    }
}

public class ShoppingTripItemConfiguration : IEntityTypeConfiguration<ShoppingTripItem>
{
    public void Configure(EntityTypeBuilder<ShoppingTripItem> builder)
    {
        builder.ToTable("shopping_trip_items");
        builder.Property(i => i.Text).HasMaxLength(200);
        builder.Property(i => i.Note).HasMaxLength(500);
        builder.Property(i => i.SuggestedQuantity).HasPrecision(14, 3);
        builder.Property(i => i.BoughtQuantity).HasPrecision(14, 3);
        builder.HasOne(i => i.Trip).WithMany(t => t.Items).HasForeignKey(i => i.TripId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.ProductRequest).WithMany().HasForeignKey(i => i.ProductRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.TripId);
        builder.HasIndex(i => i.ProductId);
        builder.HasIndex(i => i.ProductRequestId);
    }
}
