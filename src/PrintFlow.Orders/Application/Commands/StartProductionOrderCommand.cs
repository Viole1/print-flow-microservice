using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application.Commands;

/// <summary>Operator moves an Accepted order into production (spec FR-11).</summary>
public sealed class StartProductionOrderCommand(
    IOrderRepository orders,
    OrderAppService orderAppService,
    Order order,
    Guid actorId,
    long expectedVersion) : IOrderCommand
{
    public async Task<OrderDto> ExecuteAsync(CancellationToken ct = default)
    {
        DomainErrorMapper.Run(() =>
        {
            order.EnsureStartProductionAllowed();
            order.CheckVersion(expectedVersion);
        });

        OrderObservers.AttachDefault(order, orders);
        order.StartProduction(actorId);

        return await orderAppService.ToDtoAsync(order, ct);
    }
}

