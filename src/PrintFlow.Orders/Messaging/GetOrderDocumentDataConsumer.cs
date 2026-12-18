using MassTransit;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.Contracts;
using PrintFlow.Orders.Application;

namespace PrintFlow.Orders.Messaging;

/// <summary>Answers Documents' requests for the fixed order data (request/response over RabbitMQ).</summary>
public sealed class GetOrderDocumentDataConsumer(OrderDocumentDataProvider provider) : IConsumer<GetOrderDocumentData>
{
    public Task Consume(ConsumeContext<GetOrderDocumentData> context) =>
        context.RespondOrProblemAsync(() => provider.GetAsync(context.Message.OrderId, context.Message.CustomerId, context.CancellationToken));
}
