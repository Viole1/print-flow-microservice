using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Configuration;

namespace PrintFlow.Catalog.Domain.Pricing;

/// <summary>
/// Template Method (spec section 6, pattern 12): defines the common skeleton
/// <c>ItemBase = SetupFee + Quantity × UnitPrintPrice</c> (spec section 4 "Расчёт"),
/// with overridable steps for naming/annotating lines per product type.
/// </summary>
public abstract class ProductPriceCalculatorBase(Product product, ProductVariant variant, PrintItemConfiguration configuration)
    : IItemPriceCalculator
{
    protected Product Product { get; } = product;
    protected ProductVariant Variant { get; } = variant;
    protected PrintItemConfiguration Configuration { get; } = configuration;

    public ItemPriceResult Calculate()
    {
        var lines = new List<PriceLine>();

        if (Product.SetupFee != 0)
        {
            var setupFee = MoneyMath.Round(Product.SetupFee);
            lines.Add(new PriceLine("SETUP", SetupFeeDescription(), 1, setupFee, setupFee, 0));
        }

        var printAmount = MoneyMath.Round(Configuration.Quantity * Variant.UnitPrice);
        lines.Add(new PriceLine("PRINT", PrintLineDescription(), Configuration.Quantity, Variant.UnitPrice, printAmount, 1));

        var total = MoneyMath.Round(lines.Sum(l => l.Amount));
        return new ItemPriceResult(lines, total);
    }

    protected virtual string SetupFeeDescription() => $"{Product.Name} setup fee";

    protected virtual string PrintLineDescription() => $"{Product.Name} printing ({Configuration.Quantity} pcs)";
}

public sealed class BusinessCardPriceCalculator(Product product, ProductVariant variant, PrintItemConfiguration configuration)
    : ProductPriceCalculatorBase(product, variant, configuration);

public sealed class PosterPriceCalculator(Product product, ProductVariant variant, PrintItemConfiguration configuration)
    : ProductPriceCalculatorBase(product, variant, configuration);

public sealed class BookletPriceCalculator(Product product, ProductVariant variant, PrintItemConfiguration configuration)
    : ProductPriceCalculatorBase(product, variant, configuration)
{
    protected override string PrintLineDescription()
        => $"{Product.Name} printing ({Configuration.Quantity} pcs, {Configuration.FoldCount} fold(s))";
}

public static class ProductPriceCalculatorFactory
{
    public static ProductPriceCalculatorBase Create(Product product, ProductVariant variant, PrintItemConfiguration configuration) =>
        product.Code switch
        {
            ProductCode.BusinessCard => new BusinessCardPriceCalculator(product, variant, configuration),
            ProductCode.Poster => new PosterPriceCalculator(product, variant, configuration),
            ProductCode.Booklet => new BookletPriceCalculator(product, variant, configuration),
            _ => throw new ArgumentOutOfRangeException(nameof(product), product.Code, "Unknown product code.")
        };
}
