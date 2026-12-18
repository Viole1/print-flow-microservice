namespace PrintFlow.Orders.Domain;

/// <summary>
/// Observer (spec section 6, pattern 11): <see cref="Order"/> is the Subject and notifies
/// registered observers synchronously, in the same unit of work, whenever its status changes.
/// Application-layer observers turn each notification into a persisted <see cref="OrderHistory"/>
/// row and an integration event for other services (spec FR-15 / NFR-03).
/// </summary>
public interface IOrderObserver
{
    void OnOrderEvent(Order order, string action, OrderStatus? fromStatus, OrderStatus toStatus, Guid actorId, string? comment);
}

/// <summary>Append-only audit trail of every status change (spec FR-15, table `order_history`).</summary>
public sealed class OrderHistory
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
