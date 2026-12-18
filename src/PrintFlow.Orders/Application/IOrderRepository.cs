using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

public interface IOrderRepository
{
    Task<Order?> GetActiveDraftAsync(Guid customerId, CancellationToken ct = default);

    Task<Order?> GetByIdAsync(Guid orderId, CancellationToken ct = default);

    Task AddAsync(Order order, CancellationToken ct = default);

    /// <summary>
    /// Explicitly marks a newly constructed child entity (item/service/artwork) as Added.
    /// Required because simply adding it to an already-tracked parent's collection navigation
    /// is ambiguous for EF Core (it may be treated as Unchanged instead of Added).
    /// </summary>
    void TrackNew(object entity);

    /// <summary>
    /// Queues an integration event for other services. It is delivered through the transactional
    /// outbox, i.e. stored atomically with the next <see cref="SaveChangesAsync"/>.
    /// </summary>
    void Publish<TEvent>(TEvent message) where TEvent : class;

    Task<(IReadOnlyList<Order> Items, int TotalCount)> ListByCustomerAsync(
        Guid customerId, OrderStatus? status, int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Operator queue (spec section 8 "Оператор"): all customers' orders, excluding Draft unless
    /// explicitly filtered to it (an operator only ever acts on non-Draft orders).
    /// </summary>
    Task<(IReadOnlyList<Order> Items, int TotalCount)> ListForOperatorAsync(
        OrderStatus? status, int page, int pageSize, CancellationToken ct = default);

    Task<Quote?> GetQuoteAsync(Guid orderId, Guid quoteId, CancellationToken ct = default);

    /// <summary>Full audit trail for an order, oldest first (spec FR-15, table `order_history`).</summary>
    Task<IReadOnlyList<OrderHistory>> ListHistoryAsync(Guid orderId, CancellationToken ct = default);

    Task<IdempotencyRecord?> FindIdempotencyRecordAsync(Guid userId, string operation, string key, CancellationToken ct = default);

    /// <summary>Allocates the next order number from the `order_numbers` DB sequence (spec section 7).</summary>
    Task<string> NextOrderNumberAsync(CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
