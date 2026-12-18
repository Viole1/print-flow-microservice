using PrintFlow.Catalog.Domain.Pricing;

namespace PrintFlow.Catalog.Application;

public sealed class PricingAppService(ICatalogRepository repository, ConfigurationAppService configurationAppService)
{
    public async Task<PreviewPricingResponse> PreviewAsync(BuildConfigurationRequest request, CancellationToken ct = default)
    {
        var built = await configurationAppService.BuildAsync(request, ct);
        var pricingSettings = await repository.GetActivePricingSettingsAsync(ct);

        var calculator = ItemPriceCalculatorFactory.Create(built.Product, built.Variant, built.Configuration, built.SelectedServices);
        var result = calculator.Calculate();

        var lines = result.Lines
            .OrderBy(l => l.SortOrder)
            .Select(l => new PriceLineDto(l.Code, l.Description, l.Quantity, l.UnitPrice, l.Amount, l.SortOrder))
            .ToArray();

        return new PreviewPricingResponse(lines, result.Total, pricingSettings.Currency, pricingSettings.Version);
    }
}
