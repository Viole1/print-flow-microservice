namespace PrintFlow.Contracts;

/// <summary>
/// Request/response from Documents to Orders for the fixed (submitted) order data. <see cref="CustomerId"/>
/// restricts access to the owner; null means operator access to any non-draft order. Answered with
/// <see cref="OrderDocumentData"/> or <see cref="ServiceProblem"/>.
/// </summary>
public sealed record GetOrderDocumentData(Guid OrderId, Guid? CustomerId);

public sealed record OrderDocumentItemData(
    string ProductName,
    string MaterialCode,
    string FormatCode,
    string PrintMode,
    int Quantity,
    int? FoldCount,
    IReadOnlyList<string> Services,
    decimal Total);

public sealed record OrderDocumentData(
    string Number,
    string Status,
    DateTimeOffset? SubmittedAt,
    string Currency,
    IReadOnlyList<OrderDocumentItemData> Items,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total);
