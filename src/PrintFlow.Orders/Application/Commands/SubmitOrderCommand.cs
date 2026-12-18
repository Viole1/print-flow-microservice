using System.Text.Json;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application.Commands;

/// <summary>
/// First submission of a Draft order (spec FR-07): validates the quote, fixes configuration/price
/// snapshots on every item, assigns the order number, and persists the price-line breakdown.
/// </summary>
public sealed class SubmitOrderCommand(
    IOrderRepository orders,
    OrderAppService orderAppService,
    Order order,
    Guid actorId,
    long expectedVersion,
    Guid quoteId) : IOrderCommand
{
    public async Task<OrderDto> ExecuteAsync(CancellationToken ct = default)
    {
        DomainErrorMapper.Run(() =>
        {
            order.EnsureSubmittable();
            order.CheckVersion(expectedVersion);
        });

        if (order.Items.Count == 0)
        {
            throw ProblemException.BadRequest(ErrorCodes.EmptyOrder, "Cannot submit an order without items.");
        }

        var priced = await orderAppService.PriceAsync(order, requireArtwork: true, includeSnapshots: true, ct: ct);

        var quote = await orders.GetQuoteAsync(order.Id, quoteId, ct)
            ?? throw ProblemException.NotFound("NOT_FOUND", "Quote not found.");

        var now = DateTimeOffset.UtcNow;
        if (quote.IsExpired(now))
        {
            throw ProblemException.Conflict(ErrorCodes.QuoteExpired, "The quote has expired; create a new one.");
        }
        if (quote.OrderVersion != order.Version)
        {
            throw ProblemException.Conflict(ErrorCodes.OrderVersionConflict, "The order changed after the quote was created; create a new quote.");
        }

        if (priced.PricingVersion != quote.PricingVersion || priced.Total != quote.Total)
        {
            throw ProblemException.Conflict(ErrorCodes.PriceChanged, "Pricing changed after the quote was created; create a new quote.");
        }

        for (var i = 0; i < order.Items.Count; i++)
        {
            var item = order.Items[i];
            var catalog = priced.Items[i].Snapshot!;

            var snapshot = new ItemConfigurationSnapshotDto(
                catalog.ProductCode,
                catalog.ProductName,
                item.VariantId,
                catalog.MaterialCode,
                catalog.FormatCode,
                catalog.PrintMode,
                item.Quantity,
                item.FoldCount,
                catalog.Services.Select(s => new ItemServiceSnapshotDto(s.Code, s.Name, s.ChargeType, s.Price)).ToArray());

            item.Snapshot(JsonSerializer.Serialize(snapshot), catalog.UnitPrice, catalog.SetupFee);
        }

        var number = await orders.NextOrderNumberAsync(ct);
        order.Subtotal = priced.Subtotal;
        order.DiscountAmount = priced.Discount;
        order.UrgencyFee = priced.UrgencyFee;
        order.DeliveryFee = priced.DeliveryFee;
        order.Total = priced.Total;
        order.PricingVersion = priced.PricingVersion;

        OrderObservers.AttachDefault(order, orders);
        order.MarkSubmitted(number, actorId);

        foreach (var line in priced.Lines)
        {
            orders.TrackNew(new OrderPriceLine
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                OrderItemId = null,
                Code = line.Code,
                Description = line.Description,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                Amount = line.Amount,
                SortOrder = line.SortOrder
            });
        }

        return await orderAppService.ToDtoAsync(order, ct);
    }
}

