namespace PrintFlow.Catalog.Domain.Pricing;

public sealed record PriceLine(
    string Code,
    string Description,
    int Quantity,
    decimal? UnitPrice,
    decimal Amount,
    int SortOrder);

