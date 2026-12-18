using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Pricing;
using Xunit;

namespace PrintFlow.Catalog.Tests.Pricing;

public sealed class DiscountStrategyTests
{
    private static PricingSettings Settings() => new()
    {
        Id = Guid.NewGuid(),
        Version = 1,
        Currency = "EUR",
        UrgencyRate = 0.20m,
        DeliveryFee = 10m,
        VolumeThreshold = 100m,
        VolumeDiscountRate = 0.05m,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static PromoCode Promo(decimal minSubtotal = 50m, decimal rate = 0.10m, bool active = true) => new()
    {
        Id = Guid.NewGuid(),
        Code = "PRINT10",
        DiscountRate = rate,
        MinSubtotal = minSubtotal,
        ValidFrom = DateTimeOffset.UtcNow.AddYears(-1),
        ValidTo = DateTimeOffset.UtcNow.AddYears(1),
        IsActive = active
    };

    [Fact]
    public void BelowAllThresholds_NoDiscount()
    {
        var result = DiscountSelector.SelectBest(49m, Settings(), null);
        Assert.Equal("NONE", result.Code);
        Assert.Equal(0m, result.Amount);
    }

    [Fact]
    public void AtVolumeThreshold_AppliesVolumeDiscount()
    {
        var result = DiscountSelector.SelectBest(100m, Settings(), null);
        Assert.Equal("VOLUME", result.Code);
        Assert.Equal(5m, result.Amount); // 100 * 0.05
    }

    [Fact]
    public void BelowVolumeButAbovePromoThreshold_AppliesPromo()
    {
        var result = DiscountSelector.SelectBest(60m, Settings(), Promo());
        Assert.Equal("PRINT10", result.Code);
        Assert.Equal(6m, result.Amount); // 60 * 0.10
    }

    [Fact]
    public void WhenBothApply_PicksTheBiggerDiscount()
    {
        // Subtotal 200: volume = 10 (5%), promo = 20 (10%) -> promo wins.
        var result = DiscountSelector.SelectBest(200m, Settings(), Promo());
        Assert.Equal("PRINT10", result.Code);
        Assert.Equal(20m, result.Amount);
    }

    [Fact]
    public void WhenDiscountsAreEqual_VolumeWins()
    {
        // Make promo rate equal to volume rate (5%) so both yield the same amount at subtotal 100.
        var promo = Promo(minSubtotal: 50m, rate: 0.05m);
        var result = DiscountSelector.SelectBest(100m, Settings(), promo);
        Assert.Equal("VOLUME", result.Code);
    }

    [Fact]
    public void InactivePromo_DoesNotApply()
    {
        var promo = Promo(active: false);
        var result = DiscountSelector.SelectBest(60m, Settings(), promo);
        Assert.Equal("NONE", result.Code);
    }

    [Fact]
    public void DiscountsDoNotStack()
    {
        // Both volume and promo would apply at subtotal 200, but only one discount is ever returned.
        var result = DiscountSelector.SelectBest(200m, Settings(), Promo());
        Assert.True(result.Code is "VOLUME" or "PRINT10");
    }
}
