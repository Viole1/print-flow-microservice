using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Infrastructure.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("products");
        b.HasKey(p => p.Id);
        b.Property(p => p.Code).HasConversion<string>().HasMaxLength(64).IsRequired();
        b.HasIndex(p => p.Code).IsUnique();
        b.Property(p => p.Name).HasMaxLength(256).IsRequired();
        b.Property(p => p.SetupFee).HasColumnType("numeric(18,2)");
        b.HasMany(p => p.Variants).WithOne(v => v.Product).HasForeignKey(v => v.ProductId);
        b.Ignore(p => p.AvailableServices);
    }
}

public sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> b)
    {
        b.ToTable("materials");
        b.HasKey(m => m.Id);
        b.Property(m => m.Code).HasConversion<string>().HasMaxLength(64).IsRequired();
        b.HasIndex(m => m.Code).IsUnique();
        b.Property(m => m.Name).HasMaxLength(256).IsRequired();
    }
}

public sealed class FormatConfiguration : IEntityTypeConfiguration<Format>
{
    public void Configure(EntityTypeBuilder<Format> b)
    {
        b.ToTable("formats");
        b.HasKey(f => f.Id);
        b.Property(f => f.Code).HasConversion<string>().HasMaxLength(64).IsRequired();
        b.HasIndex(f => f.Code).IsUnique();
        b.Property(f => f.Name).HasMaxLength(256).IsRequired();
    }
}

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> b)
    {
        b.ToTable("product_variants");
        b.HasKey(v => v.Id);
        b.Property(v => v.PrintMode).HasConversion<string>().HasMaxLength(32).IsRequired();
        b.Property(v => v.UnitPrice).HasColumnType("numeric(18,4)");
        b.HasOne(v => v.Material).WithMany().HasForeignKey(v => v.MaterialId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.Format).WithMany().HasForeignKey(v => v.FormatId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => new { v.ProductId, v.MaterialId, v.FormatId, v.PrintMode }).IsUnique();
    }
}

public sealed class ServiceOptionConfiguration : IEntityTypeConfiguration<ServiceOption>
{
    public void Configure(EntityTypeBuilder<ServiceOption> b)
    {
        b.ToTable("service_options");
        b.HasKey(s => s.Id);
        b.Property(s => s.Code).HasConversion<string>().HasMaxLength(64).IsRequired();
        b.HasIndex(s => s.Code).IsUnique();
        b.Property(s => s.Name).HasMaxLength(256).IsRequired();
        b.Property(s => s.ChargeType).HasConversion<string>().HasMaxLength(32).IsRequired();
        b.Property(s => s.Price).HasColumnType("numeric(18,4)");
    }
}

public sealed class ProductServiceConfiguration : IEntityTypeConfiguration<ProductService>
{
    public void Configure(EntityTypeBuilder<ProductService> b)
    {
        b.ToTable("product_services");
        b.HasKey(ps => new { ps.ProductId, ps.ServiceOptionId });
        b.HasOne<Product>().WithMany().HasForeignKey(ps => ps.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ServiceOption>().WithMany().HasForeignKey(ps => ps.ServiceOptionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PricingSettingsConfiguration : IEntityTypeConfiguration<PricingSettings>
{
    public void Configure(EntityTypeBuilder<PricingSettings> b)
    {
        b.ToTable("pricing_settings");
        b.HasKey(p => p.Id);
        b.Property(p => p.Currency).HasMaxLength(8).IsRequired();
        b.Property(p => p.UrgencyRate).HasColumnType("numeric(18,4)");
        b.Property(p => p.DeliveryFee).HasColumnType("numeric(18,2)");
        b.Property(p => p.VolumeThreshold).HasColumnType("numeric(18,2)");
        b.Property(p => p.VolumeDiscountRate).HasColumnType("numeric(18,4)");
        b.HasIndex(p => p.Version).IsUnique();
    }
}

public sealed class PromoCodeConfiguration : IEntityTypeConfiguration<PromoCode>
{
    public void Configure(EntityTypeBuilder<PromoCode> b)
    {
        b.ToTable("promo_codes");
        b.HasKey(p => p.Id);
        b.Property(p => p.Code).HasMaxLength(64).IsRequired();
        b.HasIndex(p => p.Code).IsUnique();
        b.Property(p => p.DiscountRate).HasColumnType("numeric(18,4)");
        b.Property(p => p.MinSubtotal).HasColumnType("numeric(18,2)");
    }
}
