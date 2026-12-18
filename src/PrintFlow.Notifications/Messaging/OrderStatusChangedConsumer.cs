using MassTransit;
using PrintFlow.Contracts;
using PrintFlow.Notifications.Application;

namespace PrintFlow.Notifications.Messaging;

/// <summary>Consumes the Orders service's status-change events (published through its outbox).</summary>
public sealed class OrderStatusChangedConsumer(NotificationRecorder recorder) : IConsumer<OrderStatusChanged>
{
    public Task Consume(ConsumeContext<OrderStatusChanged> context) =>
        recorder.RecordAsync(context.Message, context.CancellationToken);
}
