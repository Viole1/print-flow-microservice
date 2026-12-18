using Microsoft.EntityFrameworkCore;
using PrintFlow.BuildingBlocks.Http;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Notifications;
using PrintFlow.Notifications.Application;
using PrintFlow.Notifications.Infrastructure;
using PrintFlow.Notifications.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddPrintFlowAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<NotificationsDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddScoped<INotificationRepository, EfNotificationRepository>();
builder.Services.AddScoped<NotificationAppService>();
builder.Services.AddScoped<NotificationRecorder>();
builder.Services.AddScoped<RecipientRegistrar>();

// Real external integration: e-mail copies of notifications go out through an SMTP server.
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

builder.Services.AddPrintFlowMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<OrderStatusChangedConsumer>();
    bus.AddConsumer<UserRegisteredConsumer>();
});

var app = builder.Build();

app.UsePrintFlowErrorHandling();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok());

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
}

app.Run();

namespace PrintFlow.Notifications
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class NotificationsServiceMarker;
}
