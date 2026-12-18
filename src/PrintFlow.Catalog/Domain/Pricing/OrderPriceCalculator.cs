using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Pricing;

public sealed record OrderPriceResult(
    IReadOnlyList<PriceLine> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal UrgencyFee,
    decimal DeliveryFee,
    decimal Total);

public sealed class OrderPriceCalculator
{
    public OrderPriceResult Calculate(
        IReadOnlyList<ItemPriceResult> items,
        PricingSettings settings,
        bool isUrgent,
        bool requiresDelivery,
        PromoCode? promo)
    {
        var lines = new List<PriceLine>();
        decimal subtotal = 0m;
        foreach (var item in items)
        {
            lines.AddRange(item.Lines);
            subtotal += item.Total;
        }

        subtotal = MoneyMath.Round(subtotal);

        var discount = DiscountSelector.SelectBest(subtotal, settings, promo);
        if (discount.Amount > 0)
        {
            lines.Add(new PriceLine(discount.Code, discount.Description, 1, null, -discount.Amount, 1000));
        }

        var afterDiscount = MoneyMath.Round(subtotal - discount.Amount);

        var urgencyFee = isUrgent ? MoneyMath.Round(afterDiscount * settings.UrgencyRate) : 0m;
        if (urgencyFee > 0)
        {
            lines.Add(new PriceLine("URGENCY", "Urgency fee", 1, null, urgencyFee, 1001));
        }

        var deliveryFee = requiresDelivery ? MoneyMath.Round(settings.DeliveryFee) : 0m;
        if (deliveryFee > 0)
        {
            lines.Add(new PriceLine("DELIVERY", "Delivery fee", 1, null, deliveryFee, 1002));
        }

        var total = MoneyMath.Round(afterDiscount + urgencyFee + deliveryFee);

        return new OrderPriceResult(lines, subtotal, discount.Amount, urgencyFee, deliveryFee, total);
    }
}
