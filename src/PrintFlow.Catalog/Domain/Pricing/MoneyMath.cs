namespace PrintFlow.Catalog.Domain.Pricing;

public static class MoneyMath
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

