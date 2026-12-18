using Microsoft.EntityFrameworkCore;
using PrintFlow.BuildingBlocks.Http;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.Catalog;
using PrintFlow.Catalog.Application;
using PrintFlow.Catalog.Infrastructure;
using PrintFlow.Catalog.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddScoped<ICatalogRepository, EfCatalogRepository>();
builder.Services.AddScoped<CatalogAppService>();
builder.Services.AddScoped<ConfigurationAppService>();
builder.Services.AddScoped<PricingAppService>();
builder.Services.AddScoped<OrderPricingService>();

builder.Services.AddPrintFlowMessaging(builder.Configuration, bus => bus.AddConsumer<PriceOrderConsumer>());

var app = builder.Build();

app.UsePrintFlowErrorHandling();
app.MapControllers();
app.MapGet("/health", () => Results.Ok());

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
}

app.Run();

namespace PrintFlow.Catalog
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class CatalogServiceMarker;
}
