namespace PrintFlow.Orders.Application.Commands;

/// <summary>
/// Command (spec section 6, pattern 10): each customer/operator action against an order is an
/// executable object, not just a DTO named "Command". <see cref="CheckoutFacade"/> and
/// <see cref="OperatorOrderAppService"/> construct and run these, wrapping them with the shared
/// <see cref="IdempotencyGuard"/>. Undo is explicitly out of scope (spec section 6).
/// </summary>
public interface IOrderCommand
{
    Task<OrderDto> ExecuteAsync(CancellationToken ct = default);
}

