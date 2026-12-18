namespace PrintFlow.Documents.Domain;

/// <summary>Order confirmation document format (spec section 8, `GET /orders/{id}/documents/{format}`).</summary>
public enum DocumentFormat
{
    Html,
    Pdf,
    Text
}

/// <summary>Cached rendered order confirmation document (spec section 7 `order_documents`, FR-13).</summary>
public sealed class OrderDocument
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public DocumentFormat Format { get; set; }
    public int TemplateVersion { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
