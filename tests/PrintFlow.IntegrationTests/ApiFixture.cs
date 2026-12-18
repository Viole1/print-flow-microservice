using System.Net;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using PrintFlow.Catalog;
using PrintFlow.Documents;
using PrintFlow.Gateway;
using PrintFlow.Identity;
using PrintFlow.Notifications;
using PrintFlow.Orders;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Yarp.ReverseProxy.Forwarder;

namespace PrintFlow.IntegrationTests;

/// <summary>
/// The whole system in one process: a PostgreSQL and a RabbitMQ container, the five services (each
/// with its own database, talking to each other over the real broker) and the gateway. Only the
/// gateway's HTTP hops to the services are in-memory; tests talk to the gateway like a client would.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private const string RabbitUser = "printflow";
    private const string RabbitPassword = "printflow";
    private const string JwtSigningKey = "integration-tests-only-signing-key-0123456789";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3.13-alpine")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();

    // A real SMTP server (with an HTTP API to read the inbox) standing in for the e-mail provider.
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(8025).ForPath("/livez")))
        .Build();
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "printflow-it-" + Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _factories = [];

    private WebApplicationFactory<GatewayMarker> _gateway = null!;
    private WebApplicationFactory<CatalogServiceMarker> _catalog = null!;

    public const string OperatorEmail = "operator@printflow.local";
    public const string OperatorPassword = "Operator#12345";

    /// <summary>The Catalog service's container, for tests that change catalog data directly.</summary>
    public IServiceProvider CatalogServices => _catalog.Services;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync(), _mailpit.StartAsync());

        // Started one by one: each factory runs its service's Program entry point.
        _catalog = Start<CatalogServiceMarker>("catalog", _ => { });
        var orders = Start<OrdersServiceMarker>("orders", host =>
            host.UseSetting("ArtworkStorage:RootPath", Path.Combine(_storageRoot, "artworks")));
        var documents = Start<DocumentsServiceMarker>("documents", host =>
            host.UseSetting("DocumentStorage:RootPath", Path.Combine(_storageRoot, "documents")));
        var notifications = Start<NotificationsServiceMarker>("notifications", host =>
        {
            host.UseSetting("Smtp:Host", _mailpit.Hostname);
            host.UseSetting("Smtp:Port", _mailpit.GetMappedPublicPort(1025).ToString());
        });
        var identity = Start<IdentityServiceMarker>("identity", host =>
        {
            host.UseSetting("Seed:Operator:Email", OperatorEmail);
            host.UseSetting("Seed:Operator:Password", OperatorPassword);
        });

        var handlers = new Dictionary<string, HttpMessageInvoker>(StringComparer.OrdinalIgnoreCase)
        {
            ["identity"] = new(identity.Server.CreateHandler()),
            ["catalog"] = new(_catalog.Server.CreateHandler()),
            ["orders"] = new(orders.Server.CreateHandler()),
            ["documents"] = new(documents.Server.CreateHandler()),
            ["notifications"] = new(notifications.Server.CreateHandler())
        };

        _gateway = new WebApplicationFactory<GatewayMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IForwarderHttpClientFactory>(new InMemoryForwarderHttpClientFactory(handlers)));
        });
        _factories.Add(_gateway);
        _ = _gateway.Server;
    }

    /// <summary>A client with its own cookie jar, i.e. its own session.</summary>
    public ApiSession NewSession() => new(_gateway.CreateClient(new WebApplicationFactoryClientOptions
    {
        HandleCookies = true,
        AllowAutoRedirect = false
    }));

    private WebApplicationFactory<TMarker> Start<TMarker>(string database, Action<IWebHostBuilder> configure)
        where TMarker : class
    {
        var connection = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = $"printflow_it_{database}"
        }.ConnectionString;

        var factory = new WebApplicationFactory<TMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Development);
            builder.UseSetting("ConnectionStrings:Default", connection);
            builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
            builder.UseSetting("RabbitMq:Host", _rabbit.Hostname);
            builder.UseSetting("RabbitMq:Port", _rabbit.GetMappedPublicPort(5672).ToString());
            builder.UseSetting("RabbitMq:Username", RabbitUser);
            builder.UseSetting("RabbitMq:Password", RabbitPassword);
            configure(builder);
        });

        _factories.Add(factory);
        _ = factory.Server;
        return factory;
    }

    /// <summary>The e-mails the SMTP server has received for an address (newest first).</summary>
    public async Task<IReadOnlyList<ReceivedMail>> MailsToAsync(string address)
    {
        using var http = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
        using var inbox = System.Text.Json.JsonDocument.Parse(await http.GetStringAsync("api/v1/messages?limit=500"));

        return inbox.RootElement.GetProperty("messages").EnumerateArray()
            .Where(m => m.GetProperty("To").EnumerateArray()
                .Any(t => string.Equals(t.GetProperty("Address").GetString(), address, StringComparison.OrdinalIgnoreCase)))
            .Select(m => new ReceivedMail(m.GetProperty("Subject").GetString() ?? "", m.GetProperty("Snippet").GetString() ?? ""))
            .ToArray();
    }

    public async Task DisposeAsync()
    {
        foreach (var factory in Enumerable.Reverse(_factories))
        {
            factory.Dispose();
        }

        await _mailpit.DisposeAsync();
        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(_storageRoot))
        {
            Directory.Delete(_storageRoot, recursive: true);
        }
    }

    /// <summary>Delivers the gateway's proxied requests to the in-process services by destination host name.</summary>
    private sealed class InMemoryForwarderHttpClientFactory(IReadOnlyDictionary<string, HttpMessageInvoker> services)
        : IForwarderHttpClientFactory
    {
        public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) => new(new HostRoutingHandler(services));
    }

    private sealed class HostRoutingHandler(IReadOnlyDictionary<string, HttpMessageInvoker> services) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            services.TryGetValue(request.RequestUri!.Host, out var service)
                ? service.SendAsync(request, cancellationToken)
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
    }
}

public sealed record ReceivedMail(string Subject, string Snippet);

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
