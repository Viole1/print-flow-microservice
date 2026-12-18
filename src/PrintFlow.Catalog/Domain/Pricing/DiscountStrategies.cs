using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Pricing;

public sealed record DiscountResult(string Code, string Description, decimal Amount);

public interface IDiscountStrategy
{
    DiscountResult? Evaluate(decimal subtotal, PricingSettings settings, PromoCode? promo);
}

public sealed class VolumeDiscountStrategy : IDiscountStrategy
{
    public DiscountResult? Evaluate(decimal subtotal, PricingSettings settings, PromoCode? promo)
    {
        if (subtotal < settings.VolumeThreshold)
        {
            return null;
        }

        var amount = MoneyMath.Round(subtotal * settings.VolumeDiscountRate);
        return new DiscountResult("VOLUME", $"Volume discount ({settings.VolumeDiscountRate:P0})", amount);
    }
}

public sealed class PromoCodeDiscountStrategy : IDiscountStrategy
{
    public DiscountResult? Evaluate(decimal subtotal, PricingSettings settings, PromoCode? promo)
    {
        if (promo is null || !promo.IsActive || subtotal < promo.MinSubtotal)
        {
            return null;
        }

        var amount = MoneyMath.Round(subtotal * promo.DiscountRate);
        return new DiscountResult(promo.Code, $"Promo code {promo.Code}", amount);
    }
}

public sealed class NoDiscountStrategy : IDiscountStrategy
{
    public DiscountResult? Evaluate(decimal subtotal, PricingSettings settings, PromoCode? promo) =>
        new("NONE", "No discount", 0m);
}

public static class DiscountSelector
{
    private static readonly IReadOnlyList<IDiscountStrategy> Strategies =
    [
        new VolumeDiscountStrategy(),
        new PromoCodeDiscountStrategy()
    ];

    public static DiscountResult SelectBest(decimal subtotal, PricingSettings settings, PromoCode? promo)
    {
        var best = Strategies
            .Select(s => s.Evaluate(subtotal, settings, promo))
            .Where(r => r is not null)
            .Cast<DiscountResult>()
            .OrderByDescending(r => r.Amount)
            .FirstOrDefault();

        return best ?? new DiscountResult("NONE", "No discount", 0m);
    }
}
