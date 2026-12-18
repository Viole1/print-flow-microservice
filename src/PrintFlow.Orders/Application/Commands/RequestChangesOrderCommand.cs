using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application.Commands;

/// <summary>Operator returns a Submitted order for changes (spec FR-10); a comment is mandatory.</summary>
public sealed class RequestChangesOrderCommand(
    IOrderRepository orders,
    OrderAppService orderAppService,
    Order order,
    Guid actorId,
    long expectedVersion,
    string comment) : IOrderCommand
{
    public async Task<OrderDto> ExecuteAsync(CancellationToken ct = default)
    {
        DomainErrorMapper.Run(() =>
        {
            order.EnsureRequestChangesAllowed();
            order.CheckVersion(expectedVersion);
        });

        OrderObservers.AttachDefault(order, orders);
        DomainErrorMapper.Run(() => order.RequestChanges(actorId, comment));

        return await orderAppService.ToDtoAsync(order, ct);
    }
}

