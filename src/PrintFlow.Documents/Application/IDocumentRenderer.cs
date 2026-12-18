namespace PrintFlow.Documents.Application;

/// <summary>Uniform rendering contract that both the in-process HTML renderer and the
/// infrastructure's PDF-library <c>Adapter</c> (spec section 6, pattern 5) implement.</summary>
public interface IDocumentRenderer
{
    string ContentType { get; }

    string FileExtension { get; }

    Task<byte[]> RenderAsync(OrderDocumentModel model, CancellationToken ct = default);
}

