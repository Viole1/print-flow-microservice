using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Configuration;
using PrintFlow.Catalog.Domain.Pricing;
using Xunit;

namespace PrintFlow.Catalog.Tests.Pricing;

public sealed class ItemPriceCalculatorTests
{
    private static readonly Format Card90X50 = new() { Id = Guid.NewGuid(), Code = FormatCode.Card90X50, Name = "90x50 mm" };
    private static readonly Format A4 = new() { Id = Guid.NewGuid(), Code = FormatCode.A4, Name = "A4" };
    private static readonly Format A3 = new() { Id = Guid.NewGuid(), Code = FormatCode.A3, Name = "A3" };
    private static readonly Material Standard = new() { Id = Guid.NewGuid(), Code = MaterialCode.Standard, Name = "Standard" };

    private static PrintItemConfiguration BuildConfig(Product product, ProductVariant variant, Material material, Format format, int quantity, int? foldCount, params ServiceOption[] services)
    {
        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(product, variant, material, format)
            .WithQuantity(quantity)
            .WithFoldCount(foldCount);
        foreach (var s in services) builder.AddService(s);
        return builder.Build();
    }

    [Fact]
    public void BusinessCard_ItemBase_Equals_SetupFeePlusQuantityTimesUnitPrice()
    {
        var product = new Product { Id = Guid.NewGuid(), Code = ProductCode.BusinessCard, Name = "Business Card", MinQuantity = 100, SetupFee = 5m };
        var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, UnitPrice = 0.05m, SupportsUrgent = true };
        var config = BuildConfig(product, variant, Standard, Card90X50, 100, null);

        var result = ProductPriceCalculatorFactory.Create(product, variant, config).Calculate();

        // SetupFee 5 + 100 * 0.05 = 10
        Assert.Equal(10m, result.Total);
        Assert.Equal(2, result.Lines.Count);
    }

    [Fact]
    public void Poster_ItemBase_Equals_SetupFeePlusQuantityTimesUnitPrice()
    {
        var product = new Product { Id = Guid.NewGuid(), Code = ProductCode.Poster, Name = "Poster", MinQuantity = 1, SetupFee = 8m };
        var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, UnitPrice = 1.20m, SupportsUrgent = true };
        var config = BuildConfig(product, variant, Standard, A3, 5, null);

        var result = ProductPriceCalculatorFactory.Create(product, variant, config).Calculate();

        // SetupFee 8 + 5 * 1.20 = 14
        Assert.Equal(14m, result.Total);
    }

    [Fact]
    public void Booklet_ItemBase_Equals_SetupFeePlusQuantityTimesUnitPrice_AndAnnotatesFoldCount()
    {
        var product = new Product { Id = Guid.NewGuid(), Code = ProductCode.Booklet, Name = "Booklet", MinQuantity = 50, SetupFee = 10m };
        var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, UnitPrice = 0.60m, SupportsUrgent = true };
        var config = BuildConfig(product, variant, Standard, A4, 50, 2);

        var result = ProductPriceCalculatorFactory.Create(product, variant, config).Calculate();

        // SetupFee 10 + 50 * 0.60 = 40
        Assert.Equal(40m, result.Total);
        Assert.Contains("2 fold", result.Lines.Single(l => l.Code == "PRINT").Description);
    }

    [Fact]
    public void Decorators_AddServiceLinesInFixedOrder_RegardlessOfSelectionOrder()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = ProductCode.BusinessCard,
            Name = "Business Card",
            MinQuantity = 100,
            SetupFee = 5m
        };
        var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, UnitPrice = 0.05m, SupportsUrgent = true };

        var lamination = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Lamination, ChargeType = ChargeType.PerUnit, Price = 0.15m };
        var roundedCorners = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.RoundedCorners, ChargeType = ChargeType.PerUnit, Price = 0.05m };
        var packaging = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Packaging, ChargeType = ChargeType.Fixed, Price = 2m };
        product.AvailableServices = [lamination, roundedCorners, packaging];

        // Select services in reverse order; the decorator chain must still output them fixed.
        var config = BuildConfig(product, variant, Standard, Card90X50, 100, null, packaging, roundedCorners, lamination);

        var calculator = ItemPriceCalculatorFactory.Create(product, variant, config, [packaging, roundedCorners, lamination]);
        var result = calculator.Calculate();

        // Base 10 + lamination(100*0.15=15) + roundedCorners(100*0.05=5) + packaging(2) = 32
        Assert.Equal(32m, result.Total);

        var codes = result.Lines.OrderBy(l => l.SortOrder).Select(l => l.Code).ToArray();
        Assert.Equal(["SETUP", "PRINT", "Lamination", "RoundedCorners", "Packaging"], codes);
    }

    [Fact]
    public void Decorators_RoundPerUnitChargesAwayFromZero()
    {
        var product = new Product { Id = Guid.NewGuid(), Code = ProductCode.BusinessCard, Name = "Business Card", MinQuantity = 100, SetupFee = 0m };
        var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, UnitPrice = 0.05m, SupportsUrgent = true };
        var lamination = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Lamination, ChargeType = ChargeType.PerUnit, Price = 0.015m };
        product.AvailableServices = [lamination];

        var config = BuildConfig(product, variant, Standard, Card90X50, 101, null, lamination);
        var calculator = ItemPriceCalculatorFactory.Create(product, variant, config, [lamination]);
        var result = calculator.Calculate();

        // 101 * 0.015 = 1.515 -> rounds to 1.52 (AwayFromZero)
        var laminationLine = result.Lines.Single(l => l.Code == "Lamination");
        Assert.Equal(1.52m, laminationLine.Amount);
    }
}

