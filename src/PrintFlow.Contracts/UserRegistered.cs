namespace PrintFlow.Contracts;

/// <summary>
/// Integration event published by Identity (through its transactional outbox) when a customer
/// registers. Notifications keeps a local copy of the recipient's address so it can send e-mail
/// without calling Identity (event-carried state transfer).
/// </summary>
public sealed record UserRegistered(
    Guid UserId,
    string Email,
    string DisplayName,
    DateTimeOffset OccurredAt);
