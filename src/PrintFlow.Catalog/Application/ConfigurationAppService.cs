using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Configuration;

namespace PrintFlow.Catalog.Application;

public sealed record BuildConfigurationRequest(
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyCollection<Guid> ServiceOptionIds,
    bool IsUrgent = false,
    bool? HasArtwork = null);

public sealed record ConfigurationBuildResult(
    PrintItemConfiguration Configuration,
    Product Product,
    ProductVariant Variant,
    IReadOnlyList<ServiceOption> SelectedServices);

/// <summary>
/// Loads the catalog data referenced by a request and runs it through the domain
/// <see cref="PrintItemConfigurationBuilder"/>, translating domain validation failures
/// into <see cref="ProblemException"/> (spec section 8 "Ошибки").
/// </summary>
public sealed class ConfigurationAppService(ICatalogRepository repository)
{
    public async Task<ConfigurationBuildResult> BuildAsync(BuildConfigurationRequest request, CancellationToken ct = default)
    {
        var variant = await repository.GetVariantWithCatalogAsync(request.VariantId, ct)
            ?? throw ProblemException.BadRequest(DomainErrorCodes.InvalidConfiguration, "Unknown or inactive product variant.");

        var product = variant.Product!;
        var services = request.ServiceOptionIds.Count == 0
            ? []
            : await repository.GetProductServicesAsync(product.Id, request.ServiceOptionIds, ct);

        if (services.Count != request.ServiceOptionIds.Distinct().Count())
        {
            throw ProblemException.BadRequest(
                DomainErrorCodes.IncompatibleOptions,
                "One or more selected services are not available for this product.");
        }

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(product, variant, variant.Material!, variant.Format!)
            .WithQuantity(request.Quantity)
            .WithFoldCount(request.FoldCount)
            .WithUrgency(request.IsUrgent);

        if (request.HasArtwork is { } hasArtwork)
        {
            builder.RequireArtwork(hasArtwork);
        }

        foreach (var service in services)
        {
            builder.AddService(service);
        }

        try
        {
            var configuration = builder.Build();
            return new ConfigurationBuildResult(configuration, product, variant, services);
        }
        catch (DomainValidationException ex)
        {
            throw new ProblemException(400, ex.Code, ex.Message, ex.FieldErrors);
        }
    }
}
