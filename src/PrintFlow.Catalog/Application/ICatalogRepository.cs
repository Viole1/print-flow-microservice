using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Application;

/// <summary>
/// Small, scenario-specific storage interface for catalog reads (spec section 2:
/// "не вводить generic repository поверх EF Core"). Implemented by Infrastructure.
/// </summary>
public interface ICatalogRepository
{
    Task<IReadOnlyList<Product>> GetActiveProductsAsync(CancellationToken ct = default);

    /// <summary>
    /// Loads a product together with its active variants (and their material/format)
    /// and the services offered for it. Returns null if the product does not exist or is inactive.
    /// </summary>
    Task<Product?> GetProductWithCatalogAsync(Guid productId, CancellationToken ct = default);

    /// <summary>
    /// Loads a single variant together with its product, material and format
    /// (used to validate/build a <see cref="Domain.Configuration.PrintItemConfiguration"/>).
    /// </summary>
    Task<ProductVariant?> GetVariantWithCatalogAsync(Guid variantId, CancellationToken ct = default);

    /// <summary>Loads service options by id, scoped to those offered for the given product.</summary>
    Task<IReadOnlyList<ServiceOption>> GetProductServicesAsync(Guid productId, IReadOnlyCollection<Guid> serviceOptionIds, CancellationToken ct = default);

    Task<PricingSettings> GetActivePricingSettingsAsync(CancellationToken ct = default);

    Task<PromoCode?> GetActivePromoCodeAsync(string code, CancellationToken ct = default);
}
