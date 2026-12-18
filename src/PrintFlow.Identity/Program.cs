using MassTransit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PrintFlow.BuildingBlocks.Http;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Identity;
using PrintFlow.Identity.Application;
using PrintFlow.Identity.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddPrintFlowAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<IdentityServiceDbContext>(options => options.UseNpgsql(connectionString));

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<IdentityServiceDbContext>()
    .AddSignInManager<SignInManager<ApplicationUser>>()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<IAccountGateway, IdentityAccountGateway>();
builder.Services.AddScoped<AccountService>();

// Identity only publishes (UserRegistered); it consumes no messages.
builder.Services.AddPrintFlowMessaging(builder.Configuration, bus =>
{
    bus.AddEntityFrameworkOutbox<IdentityServiceDbContext>(outbox =>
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
    await scope.ServiceProvider.GetRequiredService<IdentityServiceDbContext>().Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
}

app.Run();

namespace PrintFlow.Identity
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class IdentityServiceMarker;
}
