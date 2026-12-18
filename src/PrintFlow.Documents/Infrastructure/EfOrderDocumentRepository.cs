using Microsoft.EntityFrameworkCore;
using PrintFlow.Documents.Application;
using PrintFlow.Documents.Domain;

namespace PrintFlow.Documents.Infrastructure;

public sealed class EfOrderDocumentRepository(DocumentsDbContext db) : IOrderDocumentRepository
{
    public Task<OrderDocument?> FindAsync(Guid orderId, DocumentFormat format, int templateVersion, CancellationToken ct = default) =>
        db.OrderDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrderId == orderId && d.Format == format && d.TemplateVersion == templateVersion, ct);

    public void Add(OrderDocument document) => db.OrderDocuments.Add(document);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
