namespace PrintFlow.Documents.Application;

/// <summary>Storage for rendered order documents (spec NFR-07/NFR-08).</summary>
public interface IDocumentStorage
{
    Task<string> SaveAsync(byte[] content, string extension, CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);
}
