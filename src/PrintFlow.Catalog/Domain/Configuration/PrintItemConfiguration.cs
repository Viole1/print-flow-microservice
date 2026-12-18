using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Configuration;

public sealed class PrintItemConfiguration
{
    public Guid ProductId { get; }
    public Guid VariantId { get; }
    public int Quantity { get; }
    public int? FoldCount { get; }
    public IReadOnlyCollection<Guid> ServiceOptionIds { get; }

    public bool SupportsUrgent { get; }

    internal PrintItemConfiguration(
        Guid productId,
        Guid variantId,
        int quantity,
        int? foldCount,
        IReadOnlyCollection<Guid> serviceOptionIds,
        bool supportsUrgent)
    {
        ProductId = productId;
        VariantId = variantId;
        Quantity = quantity;
        FoldCount = foldCount;
        ServiceOptionIds = serviceOptionIds;
        SupportsUrgent = supportsUrgent;
    }
}
