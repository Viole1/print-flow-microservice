using System.Text.Json;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Contracts;
using PrintFlow.Orders.Application.Commands;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Facade (spec section 6, pattern 6): coordinates the checkout steps — validating the draft,
/// recomputing the authoritative price breakdown in the Catalog service, creating/consuming a
/// time-boxed <see cref="Quote"/>, and running the Submit/Resubmit/Cancel <see cref="IOrderCommand"/>s
/// (pattern 10) behind an idempotency guard (pattern 11 observers are attached inside each
/// command). Reuses <see cref="OrderAppService"/> for ownership-checked loading/DTO mapping and pricing.
/// </summary>
public sealed class CheckoutFacade(
    IOrderRepository orders,
    OrderAppService orderAppService,
    IdempotencyGuard idempotency)
{
    private static readonly TimeSpan QuoteTtl = TimeSpan.FromMinutes(15);

    public async Task<QuoteDto> CreateQuoteAsync(Guid customerId, Guid orderId, long expectedVersion, CancellationToken ct = default)
    {
        var order = await orderAppService.GetTrackedOrderAsync(customerId, orderId, ct);
        DomainErrorMapper.Run(() =>
        {
            order.EnsureEditable();
            order.CheckVersion(expectedVersion);
        });

        if (order.Items.Count == 0)
        {
            throw ProblemException.BadRequest(ErrorCodes.EmptyOrder, "Cannot quote an order without items.");
        }

        var priced = await orderAppService.PriceAsync(order, ct: ct);
        var quote = Quote.Create(
            order.Id, order.Version, priced.PricingVersion,
            JsonSerializer.Serialize(priced.Lines), priced.Total, QuoteTtl);

        orders.TrackNew(quote);
        await orders.SaveChangesAsync(ct);

        return ToQuoteDto(quote, priced);
    }

    public Task<OrderDto> SubmitAsync(
        Guid customerId, Guid orderId, long expectedVersion, Guid quoteId, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            customerId, "SubmitOrder", idempotencyKey, $"{orderId}:{quoteId}:{expectedVersion}", orderId,
            order => new SubmitOrderCommand(orders, orderAppService, order, customerId, expectedVersion, quoteId).ExecuteAsync(ct),
            ct);

    public Task<OrderDto> ResubmitAsync(
        Guid customerId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            customerId, "ResubmitOrder", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new ResubmitOrderCommand(orders, orderAppService, order, customerId, expectedVersion).ExecuteAsync(ct),
            ct);

    public Task<OrderDto> CancelAsync(
        Guid customerId, Guid orderId, long expectedVersion, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            customerId, "CancelOrder", idempotencyKey, $"{orderId}:{expectedVersion}", orderId,
            order => new CancelOrderCommand(orders, orderAppService, order, customerId, expectedVersion).ExecuteAsync(ct),
            ct);

    /// <summary>FR-14: repeats a past order into a fresh Draft (Prototype, pattern 3; see <see cref="RepeatOrderCommand"/>).</summary>
    public Task<OrderDto> RepeatAsync(
        Guid customerId, Guid orderId, string idempotencyKey, CancellationToken ct = default) =>
        RunIdempotentAsync(
            customerId, "RepeatOrder", idempotencyKey, $"{orderId}", orderId,
            order => new RepeatOrderCommand(orders, orderAppService, order, customerId).ExecuteAsync(ct),
            ct);

    private async Task<OrderDto> RunIdempotentAsync(
        Guid customerId, string operation, string idempotencyKey, string requestPayload, Guid orderId,
        Func<Order, Task<OrderDto>> runCommand, CancellationToken ct)
    {
        var requestHash = IdempotencyGuard.Hash(requestPayload);
        var replay = await idempotency.TryReplayAsync<OrderDto>(customerId, operation, idempotencyKey, requestHash, ct);
        if (replay is not null)
        {
            return replay;
        }

        var order = await orderAppService.GetTrackedOrderAsync(customerId, orderId, ct);
        var dto = await runCommand(order);

        idempotency.RecordPending(customerId, operation, idempotencyKey, requestHash, dto);
        await orders.SaveChangesAsync(ct);
        return dto;
    }

    private static QuoteDto ToQuoteDto(Quote quote, PriceOrderResponse priced) => new(
        quote.Id,
        quote.OrderVersion,
        quote.PricingVersion,
        priced.Currency,
        priced.Lines
            .Select(l => new PriceLineDto(l.Code, l.Description, l.Quantity, l.UnitPrice, l.Amount, l.SortOrder))
            .ToArray(),
        priced.Subtotal,
        priced.Discount,
        priced.UrgencyFee,
        priced.DeliveryFee,
        priced.Total,
        quote.ExpiresAt);
}

public sealed record ItemServiceSnapshotDto(string Code, string Name, string ChargeType, decimal Price);

public sealed record ItemConfigurationSnapshotDto(
    string ProductCode,
    string ProductName,
    Guid VariantId,
    string MaterialCode,
    string FormatCode,
    string PrintMode,
    int Quantity,
    int? FoldCount,
    IReadOnlyList<ItemServiceSnapshotDto> Services);




