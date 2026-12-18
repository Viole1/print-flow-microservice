using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Configuration;

/// <summary>
/// Builder for <see cref="PrintItemConfiguration"/> (GoF Builder, spec section 6, pattern 1).
/// <see cref="Build"/> checks structural completeness (product/variant/quantity present) and
/// then runs the Chain of Responsibility (<see cref="PrintItemValidationChain"/>, spec section 4 "Учебные ограничения").
/// Callers (Application layer) are responsible for loading the referenced catalog entities.
/// </summary>
public sealed class PrintItemConfigurationBuilder
{
    private static readonly PrintItemValidationHandler Chain = PrintItemValidationChain.Create();

    private bool _urgent;
    private bool _artworkRequired;
    private bool _hasArtwork;
    private Product? _product;
    private ProductVariant? _variant;
    private Material? _material;
    private Format? _format;
    private int? _quantity;
    private int? _foldCount;
    private readonly List<ServiceOption> _services = [];

    public PrintItemConfigurationBuilder ForVariant(Product product, ProductVariant variant, Material material, Format format)
    {
        _product = product;
        _variant = variant;
        _material = material;
        _format = format;
        return this;
    }

    public PrintItemConfigurationBuilder WithQuantity(int quantity)
    {
        _quantity = quantity;
        return this;
    }

    public PrintItemConfigurationBuilder WithFoldCount(int? foldCount)
    {
        _foldCount = foldCount;
        return this;
    }

    public PrintItemConfigurationBuilder AddService(ServiceOption service)
    {
        _services.Add(service);
        return this;
    }

    public PrintItemConfigurationBuilder WithUrgency(bool isUrgent)
    {
        _urgent = isUrgent;
        return this;
    }

    /// <summary>Enables the artwork check; omitted for preview pricing.</summary>
    public PrintItemConfigurationBuilder RequireArtwork(bool hasArtwork)
    {
        _artworkRequired = true;
        _hasArtwork = hasArtwork;
        return this;
    }

    public PrintItemConfiguration Build()
    {
        if (_product is null || _variant is null || _material is null || _format is null)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                "A product variant must be selected before building a configuration.");
        }

        var context = new PrintItemConfigurationContext
        {
            Product = _product,
            Variant = _variant,
            Material = _material,
            Format = _format,
            Quantity = _quantity,
            FoldCount = _foldCount,
            SelectedServices = _services,
            UrgencyRequested = _urgent,
            ArtworkRequired = _artworkRequired,
            HasArtwork = _hasArtwork
        };

        Chain.Handle(context);

        var supportsUrgent = _variant.SupportsUrgent && _quantity <= 1000;

        return new PrintItemConfiguration(
            _product.Id,
            _variant.Id,
            _quantity!.Value,
            _foldCount,
            _services.Select(s => s.Id).ToArray(),
            supportsUrgent);
    }
}
