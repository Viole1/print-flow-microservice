using PrintFlow.Documents.Domain;

namespace PrintFlow.Documents.Application;

/// <summary>Small, scenario-specific storage interface for the rendered-document cache.</summary>
public interface IOrderDocumentRepository
{
    Task<OrderDocument?> FindAsync(Guid orderId, DocumentFormat format, int templateVersion, CancellationToken ct = default);

    void Add(OrderDocument document);

    Task SaveChangesAsync(CancellationToken ct = default);
}
