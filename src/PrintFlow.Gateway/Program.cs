var builder = WebApplication.CreateBuilder(args);

// The single public HTTP entry point: routes /api/v1/* to the owning service (see appsettings.json).
// Cookies and the Idempotency-Key / X-Order-Version headers are forwarded untouched; each service
// authenticates the session cookie itself.
builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.MapGet("/health", () => Results.Ok());
app.MapReverseProxy();

app.Run();

namespace PrintFlow.Gateway
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class GatewayMarker;
}
