using PrintFlow.Contracts;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Observer (spec section 6, pattern 11): turns every <see cref="Order"/> status-change
/// notification into a persisted audit row, in the same transaction as the mutation (NFR-03).
/// </summary>
public sealed class OrderHistoryObserver(IOrderRepository orders) : IOrderObserver
{
    public void OnOrderEvent(Order order, string action, OrderStatus? fromStatus, OrderStatus toStatus, Guid actorId, string? comment)
    {
        orders.TrackNew(new OrderHistory
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            ActorId = actorId,
            Action = action,
            FromStatus = fromStatus?.ToString(),
            ToStatus = toStatus.ToString(),
            Comment = comment,
            CreatedAt = DateTimeOffset.UtcNow
        });
    }
}

/// <summary>
/// Observer (pattern 11): announces every status change to other services as an
/// <see cref="OrderStatusChanged"/> event. The repository hands it to the transactional outbox, so
/// the event is stored atomically with the status change and delivered to RabbitMQ afterwards
/// (the Notifications service turns it into an in-app notification).
/// </summary>
public sealed class OrderStatusChangedPublisher(IOrderRepository orders) : IOrderObserver
{
    public void OnOrderEvent(Order order, string action, OrderStatus? fromStatus, OrderStatus toStatus, Guid actorId, string? comment)
    {
        orders.Publish(new OrderStatusChanged(
            Guid.NewGuid(),
            order.Id,
            order.Number,
            order.CustomerId,
            actorId,
            action,
            fromStatus?.ToString(),
            toStatus.ToString(),
            comment,
            DateTimeOffset.UtcNow));
    }
}

/// <summary>Attaches the two default observers (history + integration event) used by every command.</summary>
public static class OrderObservers
{
    public static void AttachDefault(Order order, IOrderRepository orders)
    {
        order.Subscribe(new OrderHistoryObserver(orders));
        order.Subscribe(new OrderStatusChangedPublisher(orders));
    }
}
