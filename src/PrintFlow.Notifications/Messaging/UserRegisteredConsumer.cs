using MassTransit;
using PrintFlow.Contracts;
using PrintFlow.Notifications.Application;

namespace PrintFlow.Notifications.Messaging;

/// <summary>Consumes Identity's registration events (published through its outbox).</summary>
public sealed class UserRegisteredConsumer(RecipientRegistrar registrar) : IConsumer<UserRegistered>
{
    public Task Consume(ConsumeContext<UserRegistered> context) =>
        registrar.RegisterAsync(context.Message, context.CancellationToken);
}
