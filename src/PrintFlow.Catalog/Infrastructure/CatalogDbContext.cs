using Microsoft.EntityFrameworkCore;
using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Infrastructure.Configurations;

namespace PrintFlow.Catalog.Infrastructure;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Format> Formats => Set<Format>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ServiceOption> ServiceOptions => Set<ServiceOption>();
    public DbSet<ProductService> ProductServices => Set<ProductService>();
    public DbSet<PricingSettings> PricingSettings => Set<PricingSettings>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new ProductConfiguration());
        builder.ApplyConfiguration(new MaterialConfiguration());
        builder.ApplyConfiguration(new FormatConfiguration());
        builder.ApplyConfiguration(new ProductVariantConfiguration());
        builder.ApplyConfiguration(new ServiceOptionConfiguration());
        builder.ApplyConfiguration(new ProductServiceConfiguration());
        builder.ApplyConfiguration(new PricingSettingsConfiguration());
        builder.ApplyConfiguration(new PromoCodeConfiguration());

        CatalogSeed.Apply(builder);
    }
}
