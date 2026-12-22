using StallToChain.Data.Entities;

namespace StallToChain.Domain;

public static class DemandCalculator
{
    public static decimal PriceFactor(Product product)
    {
        return PriceFactor(product.Elasticity, product.CurrentPrice, product.BasePrice);
    }

    public static decimal PriceFactor(decimal elasticity, decimal currentPrice, decimal basePrice)
    {
        if (basePrice <= 0m)
        {
            return 1m;
        }

        var raw = 1m - elasticity * (currentPrice / basePrice - 1m);
        return Math.Clamp(raw, GameRules.PriceFactorMin, GameRules.PriceFactorMax);
    }

    public static decimal MarketingFactor(decimal marketingBudget)
    {
        return 1m + GameRules.MarketingEffect * (marketingBudget / GameRules.MarketingBudgetMax);
    }

    public static decimal TrafficMultiplier(Stage stage)
    {
        return GameRules.GetStageInfo(stage).TrafficMultiplier;
    }

    public static decimal ExpectedDemand(
        Product product,
        decimal categoryWeight,
        decimal marketingBudget,
        Stage stage)
    {
        return product.BaseDemand
            * categoryWeight
            * PriceFactor(product)
            * MarketingFactor(marketingBudget)
            * TrafficMultiplier(stage);
    }

    public static int DemandUnits(decimal expectedDemand)
    {
        return Math.Max(0, (int)Math.Round(expectedDemand, 0, MidpointRounding.AwayFromZero));
    }

    public static int ThresholdUnits(decimal expectedDemand, decimal thresholdDays)
    {
        return Math.Max(0, (int)Math.Ceiling(expectedDemand * thresholdDays));
    }

    public static int TargetUnits(decimal expectedDemand, decimal targetStockDays)
    {
        return Math.Max(0, (int)Math.Ceiling(expectedDemand * targetStockDays));
    }
}
