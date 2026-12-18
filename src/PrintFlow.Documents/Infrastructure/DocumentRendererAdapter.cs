using PrintFlow.Documents.Application;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PrintFlow.Documents.Infrastructure;

/// <summary>
/// QuestPDF's own document contract (<see cref="IDocument"/>) — the "incompatible interface"
/// that <see cref="DocumentRendererAdapter"/> (spec section 6, pattern 5) adapts to
/// <see cref="IDocumentRenderer"/>.
/// </summary>
internal sealed class QuestPdfOrderDocument(OrderDocumentModel model) : IDocument
{
    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public DocumentSettings GetSettings() => DocumentSettings.Default;

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Margin(30);
            page.Size(PageSizes.A4);
            page.DefaultTextStyle(x => x.FontSize(10));

            page.Header().Column(col =>
            {
                col.Item().Text($"Order {model.Number}").FontSize(18).Bold();
                col.Item().Text($"Status: {model.Status}");
                if (model.SubmittedAt is { } submittedAt)
                {
                    col.Item().Text($"Submitted: {submittedAt:u}");
                }
            });

            page.Content().PaddingVertical(10).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(3);
                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    foreach (var title in new[] { "Product", "Variant", "Qty", "Folds", "Services", "Total" })
                    {
                        header.Cell().Text(title).Bold();
                    }
                });

                foreach (var item in model.Items)
                {
                    table.Cell().Text(item.ProductName);
                    table.Cell().Text($"{item.MaterialCode}/{item.FormatCode}/{item.PrintMode}");
                    table.Cell().Text(item.Quantity.ToString());
                    table.Cell().Text(item.FoldCount?.ToString() ?? "-");
                    table.Cell().Text(string.Join(", ", item.Services));
                    table.Cell().Text($"{item.Total:0.00} {model.Currency}");
                }
            });

            page.Footer().Column(col =>
            {
                col.Item().Text($"Subtotal: {model.Subtotal:0.00} {model.Currency}");
                col.Item().Text($"Discount: -{model.Discount:0.00} {model.Currency}");
                col.Item().Text($"Urgency fee: {model.UrgencyFee:0.00} {model.Currency}");
                col.Item().Text($"Delivery fee: {model.DeliveryFee:0.00} {model.Currency}");
                col.Item().Text($"Total: {model.Total:0.00} {model.Currency}").Bold();
            });
        });
    }
}

/// <summary>
/// Adapter (spec section 6, pattern 5): wraps the QuestPDF library's fluent/<see cref="IDocument"/>
/// API behind the application's own <see cref="IDocumentRenderer"/> contract, so the rest of the
/// system never references QuestPDF directly.
/// </summary>
public sealed class DocumentRendererAdapter : IDocumentRenderer
{
    public string ContentType => "application/pdf";
    public string FileExtension => "pdf";

    public Task<byte[]> RenderAsync(OrderDocumentModel model, CancellationToken ct = default)
    {
        var bytes = new QuestPdfOrderDocument(model).GeneratePdf();
        return Task.FromResult(bytes);
    }
}
