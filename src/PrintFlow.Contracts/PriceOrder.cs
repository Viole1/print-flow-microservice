namespace PrintFlow.Contracts;

/// <summary>
/// Request/response (RPC over RabbitMQ) from Orders to Catalog: validates every item against the live
/// catalog and returns item totals plus the full order price breakdown. Answered with
/// <see cref="PriceOrderResponse"/> or <see cref="ServiceProblem"/>.
/// </summary>
public sealed record PriceOrderRequest(
    IReadOnlyList<PriceOrderItem> Items,
    bool IsUrgent,
    bool RequiresDelivery,
    string? PromoCode,
    bool IncludeSnapshots);

/// <param name="HasArtwork">When set, the artwork step of the validation chain runs with this value.</param>
public sealed record PriceOrderItem(
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyList<Guid> ServiceOptionIds,
    bool? HasArtwork = null);

public sealed record PricedServiceSnapshot(string Code, string Name, string ChargeType, decimal Price);

/// <summary>Catalog data fixed on the order item when the order is submitted.</summary>
public sealed record PricedItemSnapshot(
    string ProductCode,
    string ProductName,
    string MaterialCode,
    string FormatCode,
    string PrintMode,
    decimal UnitPrice,
    decimal SetupFee,
    IReadOnlyList<PricedServiceSnapshot> Services);

public sealed record PricedItem(decimal Total, PricedItemSnapshot? Snapshot);

public sealed record PriceLineData(
    string Code,
    string Description,
    int Quantity,
    decimal? UnitPrice,
    decimal Amount,
    int SortOrder);

public sealed record PriceOrderResponse(
    IReadOnlyList<PricedItem> Items,
    IReadOnlyList<PriceLineData> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total,
    int PricingVersion,
    string Currency);
