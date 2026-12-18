namespace PrintFlow.Orders.Application;

public interface IArtworkStorage
{
    Task<string> SaveAsync(Stream content, CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);

    Task DeleteAsync(string storageKey, CancellationToken ct = default);
}

