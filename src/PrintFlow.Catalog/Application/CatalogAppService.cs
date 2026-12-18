using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Application;

public sealed class CatalogAppService(ICatalogRepository repository)
{
    public async Task<IReadOnlyList<ProductSummaryDto>> GetProductsAsync(CancellationToken ct = default)
    {
        var products = await repository.GetActiveProductsAsync(ct);
        return products
            .Select(p => new ProductSummaryDto(p.Id, p.Code.ToString(), p.Name, p.MinQuantity, p.SetupFee))
            .ToArray();
    }

    public async Task<ProductConfigurationDto> GetProductConfigurationAsync(Guid productId, CancellationToken ct = default)
    {
        var product = await repository.GetProductWithCatalogAsync(productId, ct)
            ?? throw ProblemException.NotFound("NOT_FOUND", "Product not found.");

        var materials = product.Variants
            .Select(v => v.Material!)
            .DistinctBy(m => m.Id)
            .Select(m => new MaterialDto(m.Id, m.Code.ToString(), m.Name))
            .ToArray();

        var formats = product.Variants
            .Select(v => v.Format!)
            .DistinctBy(f => f.Id)
            .Select(f => new FormatDto(f.Id, f.Code.ToString(), f.Name))
            .ToArray();

        var variants = product.Variants
            .Select(v => new ProductVariantDto(v.Id, v.MaterialId, v.FormatId, v.PrintMode.ToString(), v.UnitPrice, v.SupportsUrgent))
            .ToArray();

        var services = product.AvailableServices
            .Select(s => new ServiceOptionDto(s.Id, s.Code.ToString(), s.Name, s.ChargeType.ToString(), s.Price))
            .ToArray();

        return new ProductConfigurationDto(
            product.Id,
            product.Code.ToString(),
            product.Name,
            product.MinQuantity,
            product.SetupFee,
            materials,
            formats,
            variants,
            services);
    }
}
