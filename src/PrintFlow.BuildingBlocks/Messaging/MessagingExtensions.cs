using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Contracts;

namespace PrintFlow.BuildingBlocks.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";
    public ushort Port { get; set; } = 5672;
    public string VirtualHost { get; set; } = "/";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int RequestTimeoutSeconds { get; set; } = 30;
}

/// <summary>Synchronous-style call to another service over RabbitMQ (request/response).</summary>
public interface IRpcClient
{
    /// <exception cref="ProblemException">The remote service answered with a <see cref="ServiceProblem"/>.</exception>
    Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request, CancellationToken ct = default)
        where TRequest : class
        where TResponse : class;
}

internal sealed class MassTransitRpcClient(IClientFactory clientFactory, IOptions<RabbitMqOptions> options) : IRpcClient
{
    public async Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request, CancellationToken ct = default)
        where TRequest : class
        where TResponse : class
    {
        var client = clientFactory.CreateRequestClient<TRequest>(RequestTimeout.After(s: options.Value.RequestTimeoutSeconds));
        var response = await client.GetResponse<TResponse, ServiceProblem>(request, ct);

        if (response.Is(out Response<ServiceProblem>? problem))
        {
            var p = problem.Message;
            throw new ProblemException(p.StatusCode, p.Code, p.Message, p.Errors);
        }

        if (response.Is(out Response<TResponse>? ok))
        {
            return ok.Message;
        }

        throw new InvalidOperationException($"Unexpected response to {typeof(TRequest).Name}.");
    }
}

public static class MessagingExtensions
{
    /// <summary>Registers MassTransit over RabbitMQ plus <see cref="IRpcClient"/>.</summary>
    /// <param name="configure">Registers the service's consumers (and, for Orders, the EF outbox).</param>
    public static IServiceCollection AddPrintFlowMessaging(
        this IServiceCollection services, IConfiguration configuration, Action<IBusRegistrationConfigurator> configure)
    {
        var options = configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            configure(x);

            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(options.Host, options.Port, options.VirtualHost, host =>
                {
                    host.Username(options.Username);
                    host.Password(options.Password);
                });

                cfg.UseMessageRetry(retry => retry.Intervals(100, 500, 1000));
                cfg.ConfigureEndpoints(context);
            });
        });

        services.Configure<MassTransitHostOptions>(host =>
        {
            host.WaitUntilStarted = true;
            host.StartTimeout = TimeSpan.FromMinutes(2);
        });

        services.AddSingleton<IRpcClient, MassTransitRpcClient>();
        return services;
    }

    /// <summary>Replies to a request with the handler's result, or with a <see cref="ServiceProblem"/> for expected failures.</summary>
    public static async Task RespondOrProblemAsync<TResponse>(this ConsumeContext context, Func<Task<TResponse>> handler)
        where TResponse : class
    {
        try
        {
            var result = await handler();
            await context.RespondAsync(result);
        }
        catch (ProblemException ex)
        {
            await context.RespondAsync(new ServiceProblem(ex.StatusCode, ex.Code, ex.Message, ex.Errors));
        }
    }
}
