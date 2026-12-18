using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Infrastructure.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("orders");
        b.HasKey(o => o.Id);
        b.Property(o => o.Number).HasMaxLength(64);
        b.HasIndex(o => o.Number).IsUnique().HasFilter("\"Number\" IS NOT NULL");
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        b.Property(o => o.FulfillmentMethod).HasConversion<string>().HasMaxLength(32).IsRequired();
        b.Property(o => o.PromoCode).HasMaxLength(64);
        b.Property(o => o.Currency).HasMaxLength(8).IsRequired();
        b.Property(o => o.Subtotal).HasColumnType("numeric(18,2)");
        b.Property(o => o.DiscountAmount).HasColumnType("numeric(18,2)");
        b.Property(o => o.UrgencyFee).HasColumnType("numeric(18,2)");
        b.Property(o => o.DeliveryFee).HasColumnType("numeric(18,2)");
        b.Property(o => o.Total).HasColumnType("numeric(18,2)");

        // NFR-04: the explicitly incremented version also guards concurrent writes at the database.
        b.Property(o => o.Version).IsConcurrencyToken();

        b.OwnsOne(o => o.DeliveryAddress, a =>
        {
            a.ToJson();
        });

        b.HasIndex(o => new { o.CustomerId, o.CreatedAt });
        b.HasIndex(o => new { o.Status, o.CreatedAt });

        // Spec section 7: one active Draft order per customer.
        b.HasIndex(o => o.CustomerId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Draft'")
            .HasDatabaseName("IX_orders_customer_active_draft");

        b.HasMany(o => o.Items).WithOne(i => i.Order).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("order_items");
        b.HasKey(i => i.Id);
        b.Property(i => i.UnitPriceSnapshot).HasColumnType("numeric(18,4)");
        b.Property(i => i.SetupFeeSnapshot).HasColumnType("numeric(18,2)");
        b.Property(i => i.Total).HasColumnType("numeric(18,2)");

        b.HasMany(i => i.Services).WithOne().HasForeignKey(s => s.OrderItemId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(i => i.Artworks).WithOne().HasForeignKey(a => a.OrderItemId).OnDelete(DeleteBehavior.Cascade);

        // current_artwork_id -> artworks is added as a separate FK after both tables exist (spec section 7).
        b.HasOne<Artwork>().WithMany().HasForeignKey(i => i.CurrentArtworkId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OrderItemServiceConfiguration : IEntityTypeConfiguration<OrderItemService>
{
    public void Configure(EntityTypeBuilder<OrderItemService> b)
    {
        b.ToTable("order_item_services");
        b.HasKey(s => s.Id);
        b.HasIndex(s => new { s.OrderItemId, s.ServiceOptionId }).IsUnique();
    }
}

public sealed class ArtworkConfiguration : IEntityTypeConfiguration<Artwork>
{
    public void Configure(EntityTypeBuilder<Artwork> b)
    {
        b.ToTable("artworks");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.Property(a => a.OriginalName).HasMaxLength(256).IsRequired();
        b.Property(a => a.StorageKey).HasMaxLength(512).IsRequired();
        b.HasIndex(a => a.StorageKey).IsUnique();
        b.Property(a => a.ContentType).HasMaxLength(128).IsRequired();
        b.Property(a => a.Sha256).HasMaxLength(64).IsRequired();
    }
}

public sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> b)
    {
        b.ToTable("quotes");
        b.HasKey(q => q.Id);
        b.Property(q => q.BreakdownJson).HasColumnType("text").IsRequired();
        b.Property(q => q.Total).HasColumnType("numeric(18,2)");
        b.HasIndex(q => q.OrderId);
        b.HasOne<Order>().WithMany().HasForeignKey(q => q.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OrderPriceLineConfiguration : IEntityTypeConfiguration<OrderPriceLine>
{
    public void Configure(EntityTypeBuilder<OrderPriceLine> b)
    {
        b.ToTable("price_lines");
        b.HasKey(p => p.Id);
        b.Property(p => p.Code).HasMaxLength(64).IsRequired();
        b.Property(p => p.Description).HasMaxLength(256).IsRequired();
        b.Property(p => p.UnitPrice).HasColumnType("numeric(18,4)");
        b.Property(p => p.Amount).HasColumnType("numeric(18,2)");
        b.HasOne<Order>().WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<OrderItem>().WithMany().HasForeignKey(p => p.OrderItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> b)
    {
        b.ToTable("idempotency_records");
        b.HasKey(r => r.Id);
        b.Property(r => r.Operation).HasMaxLength(64).IsRequired();
        b.Property(r => r.Key).HasMaxLength(256).IsRequired();
        b.Property(r => r.RequestHash).HasMaxLength(64).IsRequired();
        b.Property(r => r.ResponseJson).HasColumnType("text").IsRequired();
        b.HasIndex(r => new { r.UserId, r.Operation, r.Key }).IsUnique();
    }
}

public sealed class OrderHistoryConfiguration : IEntityTypeConfiguration<OrderHistory>
{
    public void Configure(EntityTypeBuilder<OrderHistory> b)
    {
        b.ToTable("order_history");
        b.HasKey(h => h.Id);
        b.Property(h => h.Action).HasMaxLength(64).IsRequired();
        b.Property(h => h.FromStatus).HasMaxLength(32);
        b.Property(h => h.ToStatus).HasMaxLength(32).IsRequired();
        b.Property(h => h.Comment).HasMaxLength(1000);
        b.HasIndex(h => new { h.OrderId, h.CreatedAt });
        b.HasOne<Order>().WithMany().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

