using Microsoft.EntityFrameworkCore;
using PrintFlow.Catalog.Application;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Infrastructure;

public sealed class EfCatalogRepository(CatalogDbContext db) : ICatalogRepository
{
    public async Task<IReadOnlyList<Product>> GetActiveProductsAsync(CancellationToken ct = default)
    {
        return await db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task<Product?> GetProductWithCatalogAsync(Guid productId, CancellationToken ct = default)
    {
        var product = await db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive, ct);
        if (product is null)
        {
            return null;
        }

        product.Variants = await db.ProductVariants
            .AsNoTracking()
            .Include(v => v.Material)
            .Include(v => v.Format)
            .Where(v => v.ProductId == productId && v.IsActive)
            .ToListAsync(ct);

        var serviceIds = await db.ProductServices
            .AsNoTracking()
            .Where(ps => ps.ProductId == productId)
            .Select(ps => ps.ServiceOptionId)
            .ToListAsync(ct);

        product.AvailableServices = await db.ServiceOptions
            .AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id) && s.IsActive)
            .ToListAsync(ct);

        return product;
    }

    public async Task<ProductVariant?> GetVariantWithCatalogAsync(Guid variantId, CancellationToken ct = default)
    {
        var variant = await db.ProductVariants
            .AsNoTracking()
            .Include(v => v.Material)
            .Include(v => v.Format)
            .FirstOrDefaultAsync(v => v.Id == variantId && v.IsActive, ct);
        if (variant is null)
        {
            return null;
        }

        variant.Product = await db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == variant.ProductId && p.IsActive, ct);
        if (variant.Product is null)
        {
            return null;
        }

        var serviceIds = await db.ProductServices
            .AsNoTracking()
            .Where(ps => ps.ProductId == variant.ProductId)
            .Select(ps => ps.ServiceOptionId)
            .ToListAsync(ct);

        variant.Product.AvailableServices = await db.ServiceOptions
            .AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id) && s.IsActive)
            .ToListAsync(ct);

        return variant;
    }

    public async Task<IReadOnlyList<ServiceOption>> GetProductServicesAsync(Guid productId, IReadOnlyCollection<Guid> serviceOptionIds, CancellationToken ct = default)
    {
        var ids = serviceOptionIds.Distinct().ToArray();
        var allowedIds = await db.ProductServices
            .AsNoTracking()
            .Where(ps => ps.ProductId == productId && ids.Contains(ps.ServiceOptionId))
            .Select(ps => ps.ServiceOptionId)
            .ToListAsync(ct);

        return await db.ServiceOptions
            .AsNoTracking()
            .Where(s => allowedIds.Contains(s.Id) && s.IsActive)
            .ToListAsync(ct);
    }

    public async Task<PricingSettings> GetActivePricingSettingsAsync(CancellationToken ct = default)
    {
        return await db.PricingSettings
            .AsNoTracking()
            .OrderByDescending(p => p.Version)
            .FirstAsync(ct);
    }

    public async Task<PromoCode?> GetActivePromoCodeAsync(string code, CancellationToken ct = default)
    {
        return await db.PromoCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Code == code && p.IsActive, ct);
    }
}
