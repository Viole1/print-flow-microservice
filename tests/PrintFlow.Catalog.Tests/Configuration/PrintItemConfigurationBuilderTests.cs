using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Configuration;
using Xunit;

namespace PrintFlow.Catalog.Tests.Configuration;

public sealed class PrintItemConfigurationBuilderTests
{
    private static readonly Product BusinessCard = new()
    {
        Id = Guid.NewGuid(),
        Code = ProductCode.BusinessCard,
        Name = "Business Card",
        MinQuantity = 100,
        SetupFee = 5m,
        AvailableServices =
        [
            new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Lamination, ChargeType = ChargeType.PerUnit, Price = 0.15m },
            new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.RoundedCorners, ChargeType = ChargeType.PerUnit, Price = 0.05m },
            new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Packaging, ChargeType = ChargeType.Fixed, Price = 2m }
        ]
    };

    private static readonly Product Booklet = new()
    {
        Id = Guid.NewGuid(),
        Code = ProductCode.Booklet,
        Name = "Booklet",
        MinQuantity = 50,
        SetupFee = 10m,
        AvailableServices = [new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.Lamination, ChargeType = ChargeType.PerUnit, Price = 0.15m }]
    };

    private static readonly Format Card90X50 = new() { Id = Guid.NewGuid(), Code = FormatCode.Card90X50, Name = "90x50 mm" };
    private static readonly Format A4 = new() { Id = Guid.NewGuid(), Code = FormatCode.A4, Name = "A4" };
    private static readonly Format A5 = new() { Id = Guid.NewGuid(), Code = FormatCode.A5, Name = "A5" };

    private static readonly Material Standard = new() { Id = Guid.NewGuid(), Code = MaterialCode.Standard, Name = "Standard" };
    private static readonly Material Textured = new() { Id = Guid.NewGuid(), Code = MaterialCode.Textured, Name = "Textured" };

    private static ProductVariant Variant(Product product, Material material, Format format, bool supportsUrgent = true) => new()
    {
        Id = Guid.NewGuid(),
        ProductId = product.Id,
        MaterialId = material.Id,
        FormatId = format.Id,
        PrintMode = PrintMode.SingleSided,
        UnitPrice = 0.05m,
        SupportsUrgent = supportsUrgent
    };

    [Fact]
    public void Build_WithValidBusinessCardConfiguration_Succeeds()
    {
        var variant = Variant(BusinessCard, Standard, Card90X50);

        var config = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Standard, Card90X50)
            .WithQuantity(100)
            .AddService(BusinessCard.AvailableServices[0]) // Lamination
            .AddService(BusinessCard.AvailableServices[1]) // RoundedCorners
            .Build();

        Assert.Equal(100, config.Quantity);
        Assert.Equal(2, config.ServiceOptionIds.Count);
        Assert.True(config.SupportsUrgent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(10_001)]
    public void Build_WithInvalidQuantity_Throws(int quantity)
    {
        var variant = Variant(BusinessCard, Standard, Card90X50);

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Standard, Card90X50)
            .WithQuantity(quantity);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.InvalidConfiguration, ex.Code);
    }

    [Fact]
    public void Build_RoundedCornersForNonBusinessCard_Throws()
    {
        var variant = Variant(Booklet, Standard, A4);
        var roundedCorners = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.RoundedCorners, ChargeType = ChargeType.PerUnit, Price = 0.05m };

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(Booklet, variant, Standard, A4)
            .WithQuantity(50)
            .WithFoldCount(1)
            .AddService(roundedCorners);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.IncompatibleOptions, ex.Code);
    }

    [Fact]
    public void Build_LaminationOnTexturedMaterial_Throws()
    {
        var variant = Variant(BusinessCard, Textured, Card90X50, supportsUrgent: false);
        var lamination = BusinessCard.AvailableServices[0];

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Textured, Card90X50)
            .WithQuantity(100)
            .AddService(lamination);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.IncompatibleOptions, ex.Code);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Build_BookletA4FoldCount_ValidatesRange(int foldCount, bool expectedValid)
    {
        var variant = Variant(Booklet, Standard, A4);

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(Booklet, variant, Standard, A4)
            .WithQuantity(50)
            .WithFoldCount(foldCount);

        if (expectedValid)
        {
            var config = builder.Build();
            Assert.Equal(foldCount, config.FoldCount);
        }
        else
        {
            Assert.Throws<DomainValidationException>(() => builder.Build());
        }
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Build_BookletA5FoldCount_OnlyOneAllowed(int foldCount, bool expectedValid)
    {
        var variant = Variant(Booklet, Standard, A5);

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(Booklet, variant, Standard, A5)
            .WithQuantity(50)
            .WithFoldCount(foldCount);

        if (expectedValid)
        {
            builder.Build();
        }
        else
        {
            Assert.Throws<DomainValidationException>(() => builder.Build());
        }
    }

    [Fact]
    public void Build_BookletWithoutFoldCount_Throws()
    {
        var variant = Variant(Booklet, Standard, A4);

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(Booklet, variant, Standard, A4)
            .WithQuantity(50);

        Assert.Throws<DomainValidationException>(() => builder.Build());
    }

    [Fact]
    public void Build_NonBookletWithFoldCount_Throws()
    {
        var variant = Variant(BusinessCard, Standard, Card90X50);

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Standard, Card90X50)
            .WithQuantity(100)
            .WithFoldCount(1);

        Assert.Throws<DomainValidationException>(() => builder.Build());
    }

    [Fact]
    public void Build_ServiceNotOfferedForProduct_Throws()
    {
        var variant = Variant(Booklet, Standard, A4);
        var roundedCorners = new ServiceOption { Id = Guid.NewGuid(), Code = ServiceCode.RoundedCorners, ChargeType = ChargeType.PerUnit, Price = 0.05m };

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(Booklet, variant, Standard, A4)
            .WithQuantity(50)
            .WithFoldCount(1)
            .AddService(roundedCorners); // not in Booklet.AvailableServices

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.IncompatibleOptions, ex.Code);
    }

    [Fact]
    public void Build_DuplicateService_Throws()
    {
        var variant = Variant(BusinessCard, Standard, Card90X50);
        var lamination = BusinessCard.AvailableServices[0];

        var builder = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Standard, Card90X50)
            .WithQuantity(100)
            .AddService(lamination)
            .AddService(lamination);

        Assert.Throws<DomainValidationException>(() => builder.Build());
    }

    [Fact]
    public void Build_TexturedMaterialOverThousand_DoesNotSupportUrgent()
    {
        var variant = Variant(BusinessCard, Textured, Card90X50, supportsUrgent: false);

        var config = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Textured, Card90X50)
            .WithQuantity(100)
            .Build();

        Assert.False(config.SupportsUrgent);
    }

    [Fact]
    public void Build_QuantityOverThousand_DoesNotSupportUrgentEvenIfVariantAllows()
    {
        var variant = Variant(BusinessCard, Standard, Card90X50, supportsUrgent: true);

        var config = new PrintItemConfigurationBuilder()
            .ForVariant(BusinessCard, variant, Standard, Card90X50)
            .WithQuantity(1500)
            .Build();

        Assert.False(config.SupportsUrgent);
    }
}
