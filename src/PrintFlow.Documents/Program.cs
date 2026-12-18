using Microsoft.EntityFrameworkCore;
using PrintFlow.BuildingBlocks.Http;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Documents;
using PrintFlow.Documents.Application;
using PrintFlow.Documents.Infrastructure;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddPrintFlowAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
builder.Services.AddDbContext<DocumentsDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.Configure<DocumentStorageOptions>(builder.Configuration.GetSection(DocumentStorageOptions.SectionName));
builder.Services.AddSingleton<IDocumentStorage, FileSystemDocumentStorage>();
builder.Services.AddScoped<IOrderDocumentRepository, EfOrderDocumentRepository>();
builder.Services.AddScoped<IDocumentRenderer, DocumentRendererAdapter>();

builder.Services.AddScoped<HtmlDocumentExportService>();
builder.Services.AddScoped<PdfDocumentExportService>();
builder.Services.AddScoped<TextDocumentExportService>();
builder.Services.AddScoped<DocumentAppService>();

// This service only calls other services (Orders); it consumes no messages.
builder.Services.AddPrintFlowMessaging(builder.Configuration, _ => { });

var app = builder.Build();

app.UsePrintFlowErrorHandling();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok());

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DocumentsDbContext>().Database.MigrateAsync();
}

app.Run();

namespace PrintFlow.Documents
{
    /// <summary>Anchors integration tests (WebApplicationFactory) to this service's assembly.</summary>
    public sealed class DocumentsServiceMarker;
}
