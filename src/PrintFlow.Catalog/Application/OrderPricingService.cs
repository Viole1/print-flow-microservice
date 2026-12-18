using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain.Pricing;
using PrintFlow.Contracts;

namespace PrintFlow.Catalog.Application;

/// <summary>
/// Prices a whole order for other services (the Orders service asks over RabbitMQ): builds and
/// validates every item against the live catalog (Builder + validation chain), prices it with the
/// Template Method/Decorator calculators, then applies discount/urgency/delivery with
/// <see cref="OrderPriceCalculator"/> (Strategy). The same code path serves drafts, quotes and submission.
/// </summary>
public sealed class OrderPricingService(ICatalogRepository repository, ConfigurationAppService configurationAppService)
{
    public async Task<PriceOrderResponse> PriceAsync(PriceOrderRequest request, CancellationToken ct = default)
    {
        var settings = await repository.GetActivePricingSettingsAsync(ct);

        var itemResults = new List<ItemPriceResult>();
        var priced = new List<PricedItem>();
        foreach (var item in request.Items)
        {
            var built = await configurationAppService.BuildAsync(
                new BuildConfigurationRequest(
                    item.VariantId, item.Quantity, item.FoldCount, item.ServiceOptionIds, request.IsUrgent, item.HasArtwork), ct);

            var result = ItemPriceCalculatorFactory.Create(built.Product, built.Variant, built.Configuration, built.SelectedServices).Calculate();
            itemResults.Add(result);

            PricedItemSnapshot? snapshot = null;
            if (request.IncludeSnapshots)
            {
                snapshot = new PricedItemSnapshot(
                    built.Product.Code.ToString(),
                    built.Product.Name,
                    built.Variant.Material!.Code.ToString(),
                    built.Variant.Format!.Code.ToString(),
                    built.Variant.PrintMode.ToString(),
                    built.Variant.UnitPrice,
                    built.Product.SetupFee,
                    built.SelectedServices
                        .Select(s => new PricedServiceSnapshot(s.Code.ToString(), s.Name, s.ChargeType.ToString(), s.Price))
                        .ToArray());
            }

            priced.Add(new PricedItem(result.Total, snapshot));
        }

        var promo = await FindValidPromoAsync(request.PromoCode, ct);
        var totals = new OrderPriceCalculator().Calculate(itemResults, settings, request.IsUrgent, request.RequiresDelivery, promo);

        return new PriceOrderResponse(
            priced,
            totals.Lines
                .OrderBy(l => l.SortOrder)
                .Select(l => new PriceLineData(l.Code, l.Description, l.Quantity, l.UnitPrice, l.Amount, l.SortOrder))
                .ToArray(),
            totals.Subtotal,
            totals.Discount,
            totals.UrgencyFee,
            totals.DeliveryFee,
            totals.Total,
            settings.Version,
            settings.Currency);
    }

    private async Task<Domain.PromoCode?> FindValidPromoAsync(string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var promo = await repository.GetActivePromoCodeAsync(code, ct);
        var now = DateTimeOffset.UtcNow;
        return promo is not null && now >= promo.ValidFrom && now <= promo.ValidTo ? promo : null;
    }
}
