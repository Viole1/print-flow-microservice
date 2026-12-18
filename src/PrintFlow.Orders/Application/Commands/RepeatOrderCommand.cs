using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application.Commands;

/// <summary>
/// `POST /orders/{id}/repeat` (FR-14): clones a past order's item configurations into a new
/// Draft via <see cref="Order.CreateRepeatDraft"/> (Prototype, pattern 3) — no prices, artworks,
/// history or ids are carried over. Fails with <see cref="ErrorCodes.ActiveDraftExists"/> if the
/// customer already has an active draft (spec: "один активный черновик на пользователя").
/// </summary>
public sealed class RepeatOrderCommand(
    IOrderRepository orders,
    OrderAppService orderAppService,
    Order source,
    Guid customerId) : IOrderCommand
{
    public async Task<OrderDto> ExecuteAsync(CancellationToken ct = default)
    {
        var existingDraft = await orders.GetActiveDraftAsync(customerId, ct);
        if (existingDraft is not null)
        {
            throw ProblemException.Conflict(ErrorCodes.ActiveDraftExists, "An active draft already exists.");
        }

        var draft = Order.CreateRepeatDraft(source, customerId);
        await orders.AddAsync(draft, ct);

        // Prices are recomputed from the live catalog, never copied from the source order.
        await orderAppService.RecalculateAsync(draft, ct);
        await orders.SaveChangesAsync(ct);

        return await orderAppService.ToDtoAsync(draft, ct);
    }
}
