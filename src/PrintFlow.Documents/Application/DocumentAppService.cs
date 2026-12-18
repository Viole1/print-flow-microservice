using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.BuildingBlocks.Messaging;
using PrintFlow.Contracts;
using PrintFlow.Documents.Domain;

namespace PrintFlow.Documents.Application;

/// <summary>
/// Application service backing `GET /orders/{orderId}/documents/{format}` (FR-13): asks the Orders
/// service (RabbitMQ request/response) for the order's fixed submission data — which also performs
/// the ownership check — builds the renderer-agnostic model and dispatches to the right
/// <see cref="DocumentExportService"/> (Factory Method, pattern 2), caching the rendered bytes
/// by (order, format, template version) in `order_documents`/<see cref="IDocumentStorage"/>.
/// </summary>
public sealed class DocumentAppService(
    IRpcClient rpc,
    IOrderDocumentRepository documents,
    IDocumentStorage documentStorage,
    HtmlDocumentExportService htmlExportService,
    PdfDocumentExportService pdfExportService,
    TextDocumentExportService textExportService)
{
    private const int TemplateVersion = 1;

    /// <param name="customerId">Owner of the order; null for operator access to any submitted order.</param>
    public async Task<(Stream Content, string ContentType, string FileName)> GetOrCreateDocumentAsync(
        Guid? customerId, Guid orderId, string format, CancellationToken ct = default)
    {
        if (!Enum.TryParse<DocumentFormat>(format.Equals("txt", StringComparison.OrdinalIgnoreCase) ? "Text" : format, true, out var docFormat))
        {
            throw ProblemException.BadRequest("INVALID_REQUEST", "Format must be 'html', 'pdf' or 'txt'.");
        }

        var data = await rpc.RequestAsync<GetOrderDocumentData, OrderDocumentData>(new GetOrderDocumentData(orderId, customerId), ct);

        var (contentType, extension) = docFormat switch
        {
            DocumentFormat.Pdf => ("application/pdf", "pdf"),
            DocumentFormat.Text => ("text/plain; charset=utf-8", "txt"),
            _ => ("text/html; charset=utf-8", "html")
        };
        var fileName = $"{data.Number}.{extension}";

        var existing = await documents.FindAsync(orderId, docFormat, TemplateVersion, ct);
        if (existing is not null)
        {
            return (await documentStorage.OpenReadAsync(existing.StorageKey, ct), contentType, fileName);
        }

        var model = ToModel(data);

        var requiredFields = new RequiredFieldsVisitor();
        DocumentTreeBuilder.Build(model).Accept(requiredFields);
        if (requiredFields.MissingFields.Count > 0)
        {
            throw ProblemException.Conflict(
                "DOCUMENT_INCOMPLETE", $"Missing required fields: {string.Join(", ", requiredFields.MissingFields)}.");
        }

        DocumentExportService exportService = docFormat switch
        {
            DocumentFormat.Pdf => pdfExportService,
            DocumentFormat.Text => textExportService,
            _ => htmlExportService
        };
        var rendered = await exportService.ExportAsync(model, ct);

        var storageKey = await documentStorage.SaveAsync(rendered.Bytes, rendered.FileExtension, ct);
        documents.Add(new OrderDocument
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Format = docFormat,
            TemplateVersion = TemplateVersion,
            StorageKey = storageKey,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await documents.SaveChangesAsync(ct);

        return (new MemoryStream(rendered.Bytes), rendered.ContentType, fileName);
    }

    private static OrderDocumentModel ToModel(OrderDocumentData data) => new(
        data.Number,
        data.Status,
        data.SubmittedAt,
        data.Currency,
        data.Items
            .Select(i => new OrderDocumentItemModel(
                i.ProductName, i.MaterialCode, i.FormatCode, i.PrintMode, i.Quantity, i.FoldCount, i.Services, i.Total))
            .ToArray(),
        data.Subtotal,
        data.Discount,
        data.UrgencyFee,
        data.DeliveryFee,
        data.Total);
}
