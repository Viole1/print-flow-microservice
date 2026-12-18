using MassTransit;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.Catalog.Application;
using PrintFlow.Contracts;

namespace PrintFlow.Catalog.Messaging;

/// <summary>Answers Orders' pricing requests (request/response over RabbitMQ).</summary>
public sealed class PriceOrderConsumer(OrderPricingService pricing) : IConsumer<PriceOrderRequest>
{
    public Task Consume(ConsumeContext<PriceOrderRequest> context) =>
        context.RespondOrProblemAsync(() => pricing.PriceAsync(context.Message, context.CancellationToken));
}
