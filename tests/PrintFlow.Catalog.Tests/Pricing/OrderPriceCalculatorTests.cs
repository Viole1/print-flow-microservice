using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Pricing;
using Xunit;

namespace PrintFlow.Catalog.Tests.Pricing;

public sealed class OrderPriceCalculatorTests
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

    [Fact]
    public void FullFormula_SubtotalDiscountUrgencyDelivery_Total()
    {
        // One item with total 200 (>= volume threshold of 100).
        var item = new ItemPriceResult([new PriceLine("PRINT", "x", 1, 200m, 200m, 1)], 200m);

        var result = new OrderPriceCalculator().Calculate(
            [item],
            Settings(),
            isUrgent: true,
            requiresDelivery: true,
            promo: null);

        Assert.Equal(200m, result.Subtotal);
        Assert.Equal(10m, result.Discount); // 5% volume discount
        // UrgencyFee = Round((200 - 10) * 0.20) = 38
        Assert.Equal(38m, result.UrgencyFee);
        Assert.Equal(10m, result.DeliveryFee);
        // Total = 200 - 10 + 38 + 10 = 238
        Assert.Equal(238m, result.Total);
    }

    [Fact]
    public void NoUrgencyNoDelivery_SelfPickupNonUrgent()
    {
        var item = new ItemPriceResult([new PriceLine("PRINT", "x", 1, 40m, 40m, 1)], 40m);

        var result = new OrderPriceCalculator().Calculate([item], Settings(), isUrgent: false, requiresDelivery: false, promo: null);

        Assert.Equal(40m, result.Subtotal);
        Assert.Equal(0m, result.Discount);
        Assert.Equal(0m, result.UrgencyFee);
        Assert.Equal(0m, result.DeliveryFee);
        Assert.Equal(40m, result.Total);
    }

    [Fact]
    public void MultipleItems_SubtotalIsSumOfItemTotals()
    {
        var item1 = new ItemPriceResult([new PriceLine("PRINT", "x", 1, 30m, 30m, 1)], 30m);
        var item2 = new ItemPriceResult([new PriceLine("PRINT", "y", 1, 25m, 25m, 1)], 25m);

        var result = new OrderPriceCalculator().Calculate([item1, item2], Settings(), isUrgent: false, requiresDelivery: false, promo: null);

        Assert.Equal(55m, result.Subtotal);
        Assert.Equal(2, result.Lines.Count); // just the two items' lines, no discount/urgency/delivery lines
    }
}
