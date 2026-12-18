using System.Text.Json;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Contracts;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Builds the fixed (submission-time) order data the Documents service renders (FR-13). The
/// item descriptions come from the snapshots stored on submit, never from the live catalog.
/// </summary>
public sealed class OrderDocumentDataProvider(IOrderRepository orders)
{
    /// <param name="customerId">Owner of the order; null for operator access to any submitted order.</param>
    public async Task<OrderDocumentData> GetAsync(Guid orderId, Guid? customerId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null || (customerId is not null && order.CustomerId != customerId))
        {
            throw ProblemException.NotFound("NOT_FOUND", "Order not found.");
        }

        if (order.Number is null)
        {
            throw ProblemException.BadRequest(
                "DOCUMENT_NOT_AVAILABLE", "The order confirmation document is only available after submission.");
        }

        var items = order.Items.Select(item =>
        {
            var snapshot = item.ConfigurationSnapshotJson is null
                ? null
                : JsonSerializer.Deserialize<ItemConfigurationSnapshotDto>(item.ConfigurationSnapshotJson);

            return new OrderDocumentItemData(
                snapshot?.ProductName ?? "",
                snapshot?.MaterialCode ?? "",
                snapshot?.FormatCode ?? "",
                snapshot?.PrintMode ?? "",
                item.Quantity,
                item.FoldCount,
                snapshot?.Services.Select(s => s.Name).ToArray() ?? [],
                item.Total);
        }).ToArray();

        return new OrderDocumentData(
            order.Number,
            order.Status.ToString(),
            order.SubmittedAt,
            order.Currency,
            items,
            order.Subtotal,
            order.DiscountAmount,
            order.UrgencyFee,
            order.DeliveryFee,
            order.Total);
    }
}
