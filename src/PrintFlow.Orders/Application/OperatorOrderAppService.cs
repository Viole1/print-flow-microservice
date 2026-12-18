using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Application.Commands;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Operator actions (spec section 8 "Оператор"/FR-10/FR-11): queue listing plus the five
/// production-workflow <see cref="Commands.IOrderCommand"/>s, each guarded by the shared
/// <see cref="IdempotencyGuard"/>. An operator can never act on an order they placed themselves
/// (spec section 5 "Operator не может выполнять операторские действия над собственным заказом").
/// </summary>
public sealed class OperatorOrderAppService(
    IOrderRepository orders,
    OrderAppService orderAppService,
    IdempotencyGuard idempotency)
{
    public async Task<PagedResult<OrderSummaryDto>> ListAsync(string? status, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        OrderStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OrderStatus>(status, true, out var s))
            {
                throw ProblemException.BadRequest("INVALID_REQUEST", $"Unknown order status '{status}'.");
            }
            parsedStatus = s;
        }

        var (items, total) = await orders.ListForOperatorAsync(parsedStatus, page, pageSize, ct);
        var dtos = items
            .Select(o => new OrderSummaryDto(o.Id, o.Number, o.Status.ToString(), o.Total, o.CreatedAt, o.UpdatedAt))
            .ToArray();

        return new PagedResult<OrderSummaryDto>(dtos, page, pageSize, total);
    }

    public async Task<OrderDto> GetAsync(Guid operatorId, Guid orderId, CancellationToken ct = default)
    {
        var order = await LoadNonDraftAsync(orderId, ct);
        return await orderAppService.ToDtoAsync(order, ct);
    }

    public async Task<IReadOnlyList<OrderHistoryEntryDto>> GetHistoryAsync(Guid operatorId, Guid orderId, CancellationToken ct = default)
    {
        await LoadNonDraftAsync(orderId, ct);
        var history = await orders.ListHistoryAsync(orderId, ct);
        return history.Select(OrderAppService.ToHistoryDto).ToArray();
    }

    public Task<OrderDto> AcceptAsync(Guid operatorId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            operatorId, "AcceptOrder", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new AcceptOrderCommand(orders, orderAppService, order, operatorId, expectedVersion).ExecuteAsync(ct), ct);

    public Task<OrderDto> RequestChangesAsync(
        Guid operatorId, Guid orderId, long expectedVersion, string comment, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            operatorId, "RequestChanges", idempotencyKey, $"{orderId}:{expectedVersion}:{comment}", orderId,
            order => new RequestChangesOrderCommand(orders, orderAppService, order, operatorId, expectedVersion, comment).ExecuteAsync(ct), ct);

    public Task<OrderDto> StartProductionAsync(Guid operatorId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            operatorId, "StartProduction", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new StartProductionOrderCommand(orders, orderAppService, order, operatorId, expectedVersion).ExecuteAsync(ct), ct);

    public Task<OrderDto> MarkReadyAsync(Guid operatorId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            operatorId, "MarkReady", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new MarkReadyOrderCommand(orders, orderAppService, order, operatorId, expectedVersion).ExecuteAsync(ct), ct);

    public Task<OrderDto> CompleteAsync(Guid operatorId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            operatorId, "CompleteOrder", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new CompleteOrderCommand(orders, orderAppService, order, operatorId, expectedVersion).ExecuteAsync(ct), ct);

    private async Task<OrderDto> RunIdempotentAsync(
        Guid operatorId, string operation, string idempotencyKey, string requestPayload, Guid orderId,
        Func<Order, Task<OrderDto>> runCommand, CancellationToken ct)
    {
        var requestHash = IdempotencyGuard.Hash(requestPayload);
        var replay = await idempotency.TryReplayAsync<OrderDto>(operatorId, operation, idempotencyKey, requestHash, ct);
        if (replay is not null)
        {
            return replay;
        }

        var order = await LoadNonDraftAsync(orderId, ct);
        if (order.CustomerId == operatorId)
        {
            throw ProblemException.Forbidden("OWN_ORDER_FORBIDDEN", "An operator cannot act on an order they placed themselves.");
        }

        var dto = await runCommand(order);

        idempotency.RecordPending(operatorId, operation, idempotencyKey, requestHash, dto);
        await orders.SaveChangesAsync(ct);
        return dto;
    }

    private async Task<Order> LoadNonDraftAsync(Guid orderId, CancellationToken ct)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null || order.Status == OrderStatus.Draft)
        {
            throw ProblemException.NotFound("NOT_FOUND", "Order not found.");
        }
        return order;
    }
}
