using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Pricing;

/// <summary>
/// Decorator (spec section 6, pattern 4): wraps an inner <see cref="IItemPriceCalculator"/>
/// and adds one service's price line, without the services affecting each other's cost.
/// </summary>
public abstract class ServiceChargeDecorator(IItemPriceCalculator inner, ServiceOption service, int quantity, int sortOrder)
    : IItemPriceCalculator
{
    protected ServiceOption Service { get; } = service;

    public ItemPriceResult Calculate()
    {
        var innerResult = inner.Calculate();

        var isPerUnit = Service.ChargeType == ChargeType.PerUnit;
        var amount = MoneyMath.Round(isPerUnit ? Service.Price * quantity : Service.Price);

        var line = new PriceLine(
            Code: Service.Code.ToString(),
            Description: Description(),
            Quantity: isPerUnit ? quantity : 1,
            UnitPrice: isPerUnit ? Service.Price : null,
            Amount: amount,
            SortOrder: sortOrder);

        var lines = new List<PriceLine>(innerResult.Lines) { line };
        return new ItemPriceResult(lines, MoneyMath.Round(innerResult.Total + amount));
    }

    protected virtual string Description() => Service.Name;
}

public sealed class LaminationCharge(IItemPriceCalculator inner, ServiceOption service, int quantity)
    : ServiceChargeDecorator(inner, service, quantity, sortOrder: 2);

public sealed class RoundedCornersCharge(IItemPriceCalculator inner, ServiceOption service, int quantity)
    : ServiceChargeDecorator(inner, service, quantity, sortOrder: 3);

public sealed class PackagingCharge(IItemPriceCalculator inner, ServiceOption service, int quantity)
    : ServiceChargeDecorator(inner, service, quantity, sortOrder: 4);

public static class ItemPriceCalculatorFactory
{
    public static IItemPriceCalculator Create(
        Product product,
        ProductVariant variant,
        Configuration.PrintItemConfiguration configuration,
        IReadOnlyCollection<ServiceOption> selectedServices)
    {
        IItemPriceCalculator calculator = ProductPriceCalculatorFactory.Create(product, variant, configuration);

        var lamination = selectedServices.FirstOrDefault(s => s.Code == ServiceCode.Lamination);
        if (lamination is not null)
        {
            calculator = new LaminationCharge(calculator, lamination, configuration.Quantity);
        }

        var roundedCorners = selectedServices.FirstOrDefault(s => s.Code == ServiceCode.RoundedCorners);
        if (roundedCorners is not null)
        {
            calculator = new RoundedCornersCharge(calculator, roundedCorners, configuration.Quantity);
        }

        var packaging = selectedServices.FirstOrDefault(s => s.Code == ServiceCode.Packaging);
        if (packaging is not null)
        {
            calculator = new PackagingCharge(calculator, packaging, configuration.Quantity);
        }

        return calculator;
    }
}
