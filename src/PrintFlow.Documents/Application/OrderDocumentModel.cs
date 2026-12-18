namespace PrintFlow.Documents.Application;

/// <summary>One printed item line in an order confirmation document; built from the item's fixed
/// snapshot received from the Orders service, never the live catalog.</summary>
public sealed record OrderDocumentItemModel(
    string ProductName,
    string MaterialCode,
    string FormatCode,
    string PrintMode,
    int Quantity,
    int? FoldCount,
    IReadOnlyList<string> Services,
    decimal Total);

/// <summary>Renderer-agnostic view model for the order confirmation document (FR-13): reflects
/// only the data fixed at submission time (spec section 4 "Фиксация расчёта").</summary>
public sealed record OrderDocumentModel(
    string Number,
    string Status,
    DateTimeOffset? SubmittedAt,
    string Currency,
    IReadOnlyList<OrderDocumentItemModel> Items,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total);
