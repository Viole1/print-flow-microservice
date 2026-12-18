namespace PrintFlow.Documents.Application;

public sealed record RenderedDocument(byte[] Bytes, string ContentType, string FileExtension);

/// <summary>
/// Factory Method (spec section 6, pattern 2): defines the fixed export process — build the
/// model, obtain a renderer, render — while <see cref="CreateRenderer"/> is overridden by each
/// subclass to pick the HTML or PDF renderer.
/// </summary>
public abstract class DocumentExportService
{
    protected abstract IDocumentRenderer CreateRenderer();

    public async Task<RenderedDocument> ExportAsync(OrderDocumentModel model, CancellationToken ct = default)
    {
        var renderer = CreateRenderer();
        var bytes = await renderer.RenderAsync(model, ct);
        return new RenderedDocument(bytes, renderer.ContentType, renderer.FileExtension);
    }
}
