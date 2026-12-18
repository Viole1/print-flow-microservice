using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.Contracts;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Gateway to the Catalog service's pricing (request/response over RabbitMQ). Translates an
/// <see cref="Order"/> into a <see cref="PriceOrderRequest"/>; validation failures from the
/// catalog surface as <see cref="BuildingBlocks.Errors.ProblemException"/> with the original code.
/// </summary>
public sealed class PricingClient(IRpcClient rpc)
{
    public Task<PriceOrderResponse> PriceAsync(
        Order order, bool requireArtwork = false, bool includeSnapshots = false, CancellationToken ct = default)
    {
        var items = order.Items
            .Select(i => new PriceOrderItem(
                i.VariantId,
                i.Quantity,
                i.FoldCount,
                i.Services.Select(s => s.ServiceOptionId).ToArray(),
                requireArtwork ? i.CurrentArtworkId is not null : null))
            .ToArray();

        var request = new PriceOrderRequest(
            items,
            order.IsUrgent,
            order.FulfillmentMethod == FulfillmentMethod.Delivery,
            order.PromoCode,
            includeSnapshots);

        return rpc.RequestAsync<PriceOrderRequest, PriceOrderResponse>(request, ct);
    }
}
