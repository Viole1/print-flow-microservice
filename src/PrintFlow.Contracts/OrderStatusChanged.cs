namespace PrintFlow.Contracts;

/// <summary>
/// Integration event published by Orders (through its transactional outbox) after every order
/// status transition. <see cref="EventId"/> is unique per event and stays the same on redelivery,
/// so consumers can deduplicate.
/// </summary>
public sealed record OrderStatusChanged(
    Guid EventId,
    Guid OrderId,
    string? OrderNumber,
    Guid CustomerId,
    Guid ActorId,
    string Action,
    string? FromStatus,
    string ToStatus,
    string? Comment,
    DateTimeOffset OccurredAt);
