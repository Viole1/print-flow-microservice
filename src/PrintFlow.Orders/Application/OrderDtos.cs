namespace PrintFlow.Orders.Application;

public sealed record PriceLineDto(
    string Code,
    string Description,
    int Quantity,
    decimal? UnitPrice,
    decimal Amount,
    int SortOrder);

public sealed record DeliveryAddressDto(
    string Recipient,
    string Phone,
    string City,
    string AddressLine,
    string PostalCode);

public sealed record ArtworkDto(
    Guid Id,
    string OriginalName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    bool IsCurrent);

public sealed record OrderItemDto(
    Guid Id,
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyCollection<Guid> ServiceOptionIds,
    decimal Total,
    Guid? CurrentArtworkId,
    IReadOnlyList<ArtworkDto> Artworks);

public sealed record OrderDto(
    Guid Id,
    string? Number,
    string Status,
    bool IsUrgent,
    string FulfillmentMethod,
    DeliveryAddressDto? DeliveryAddress,
    string? PromoCode,
    string Currency,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total,
    long Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<OrderItemDto> Items);

public sealed record OrderSummaryDto(
    Guid Id,
    string? Number,
    string Status,
    decimal Total,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record UpsertOrderItemRequest(
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyCollection<Guid> ServiceOptionIds);

public sealed record UpdateOrderRequest(
    bool? IsUrgent,
    string? FulfillmentMethod,
    DeliveryAddressDto? DeliveryAddress,
    string? PromoCode);

public sealed record QuoteDto(
    Guid QuoteId,
    long OrderVersion,
    int PricingVersion,
    string Currency,
    IReadOnlyList<PriceLineDto> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total,
    DateTimeOffset ExpiresAt);

public sealed record OrderHistoryEntryDto(
    Guid Id,
    Guid ActorId,
    string Action,
    string? FromStatus,
    string ToStatus,
    string? Comment,
    DateTimeOffset CreatedAt);

