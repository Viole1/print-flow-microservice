using System.Globalization;
using System.Net;
using System.Text;

namespace PrintFlow.Documents.Application;

/// <summary>Escapes all user/catalog-derived text (NFR-07) into a minimal self-contained HTML document.</summary>
public sealed class HtmlDocumentRenderer : IDocumentRenderer
{
    public string ContentType => "text/html; charset=utf-8";
    public string FileExtension => "html";

    public Task<byte[]> RenderAsync(OrderDocumentModel model, CancellationToken ct = default)
    {
        var culture = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Order ")
            .Append(Encode(model.Number)).Append("</title></head><body>");
        sb.Append("<h1>Order ").Append(Encode(model.Number)).Append("</h1>");
        sb.Append("<p>Status: ").Append(Encode(model.Status)).Append("</p>");
        if (model.SubmittedAt is { } submittedAt)
        {
            sb.Append("<p>Submitted: ").Append(Encode(submittedAt.ToString("u", culture))).Append("</p>");
        }

        sb.Append("<table border=\"1\" cellpadding=\"4\" cellspacing=\"0\"><thead><tr>")
            .Append("<th>Product</th><th>Material</th><th>Format</th><th>Print mode</th>")
            .Append("<th>Quantity</th><th>Folds</th><th>Services</th><th>Total</th></tr></thead><tbody>");
        foreach (var item in model.Items)
        {
            sb.Append("<tr><td>").Append(Encode(item.ProductName)).Append("</td><td>")
                .Append(Encode(item.MaterialCode)).Append("</td><td>")
                .Append(Encode(item.FormatCode)).Append("</td><td>")
                .Append(Encode(item.PrintMode)).Append("</td><td>")
                .Append(item.Quantity).Append("</td><td>")
                .Append(item.FoldCount?.ToString(culture) ?? "-").Append("</td><td>")
                .Append(Encode(string.Join(", ", item.Services))).Append("</td><td>")
                .Append(item.Total.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency))
                .Append("</td></tr>");
        }
        sb.Append("</tbody></table>");

        sb.Append("<p>Subtotal: ").Append(model.Subtotal.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency)).Append("</p>");
        sb.Append("<p>Discount: -").Append(model.Discount.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency)).Append("</p>");
        sb.Append("<p>Urgency fee: ").Append(model.UrgencyFee.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency)).Append("</p>");
        sb.Append("<p>Delivery fee: ").Append(model.DeliveryFee.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency)).Append("</p>");
        sb.Append("<p><strong>Total: ").Append(model.Total.ToString("0.00", culture)).Append(' ').Append(Encode(model.Currency)).Append("</strong></p>");
        sb.Append("</body></html>");

        return Task.FromResult(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

/// <summary>Factory Method subclass (pattern 2) selecting the HTML renderer.</summary>
public sealed class HtmlDocumentExportService : DocumentExportService
{
    protected override IDocumentRenderer CreateRenderer() => new HtmlDocumentRenderer();
}
