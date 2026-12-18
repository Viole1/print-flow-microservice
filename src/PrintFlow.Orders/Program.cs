using MassTransit;
using Microsoft.EntityFrameworkCore;
using PrintFlow.BuildingBlocks.Http;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Orders;
using PrintFlow.Orders.Application;
using PrintFlow.Orders.Infrastructure;
using PrintFlow.Orders.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddPrintFlowAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<OrdersDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.Configure<ArtworkStorageOptions>(builder.Configuration.GetSection(ArtworkStorageOptions.SectionName));
builder.Services.AddSingleton<IArtworkStorage, FileSystemArtworkStorage>();
builder.Services.AddScoped<IOrderRepository, EfOrderRepository>();

builder.Services.AddScoped<PricingClient>();
builder.Services.AddScoped<OrderAppService>();
builder.Services.AddScoped<IdempotencyGuard>();
builder.Services.AddScoped<CheckoutFacade>();
builder.Services.AddScoped<OperatorOrderAppService>();
builder.Services.AddScoped<OrderDocumentDataProvider>();

builder.Services.AddPrintFlowMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<GetOrderDocumentDataConsumer>();

    // Transactional outbox: OrderStatusChanged events are saved together with the order changes.
    bus.AddEntityFrameworkOutbox<OrdersDbContext>(outbox =>
    {
        outbox.UsePostgres();
        outbox.UseBusOutbox();
    });
});

var app = builder.Build();

app.UsePrintFlowErrorHandling();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok());

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();
}

app.Run();

namespace PrintFlow.Orders
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class OrdersServiceMarker;
}
