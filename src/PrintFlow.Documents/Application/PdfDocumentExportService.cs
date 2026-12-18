namespace PrintFlow.Documents.Application;

/// <summary>
/// Factory Method subclass (spec section 6, pattern 2) selecting the PDF renderer — the
/// infrastructure-provided <see cref="IDocumentRenderer"/> implementation that adapts the
/// PDF library (pattern 5, see <c>DocumentRendererAdapter</c> in PrintFlow.Documents.Infrastructure).
/// </summary>
public sealed class PdfDocumentExportService(IDocumentRenderer pdfRenderer) : DocumentExportService
{
    protected override IDocumentRenderer CreateRenderer() => pdfRenderer;
}
