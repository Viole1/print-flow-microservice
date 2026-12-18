namespace PrintFlow.Catalog.Domain.Pricing;

public sealed record ItemPriceResult(IReadOnlyList<PriceLine> Lines, decimal Total);

/// <summary>
/// Common interface for the base per-product calculator (Template Method, spec section 6,
/// pattern 12) and the service-charge decorators (Decorator, spec section 6, pattern 4).
/// </summary>
public interface IItemPriceCalculator
{
    ItemPriceResult Calculate();
}

