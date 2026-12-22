using StallToChain.Data.Entities;
using StallToChain.Domain;
using Xunit;

namespace StallToChain.Tests;

public sealed class DemandCalculatorTests
{
    [Fact]
    public void PriceFactor_UsesCurrentPriceAndClamps()
    {
        Assert.Equal(0.76m, DemandCalculator.PriceFactor(1.20m, 48.00m, 40.00m));
        Assert.Equal(0.20m, DemandCalculator.PriceFactor(2.00m, 100.00m, 40.00m));
    }

    [Fact]
    public void Demand_AtRaisedPrice_RoundsAwayFromZero()
    {
        var product = Water(price: 48.00m);
        var expected = DemandCalculator.ExpectedDemand(product, 1.00m, 0.00m, Stage.Stall);
        Assert.Equal(9.12m, expected);
        Assert.Equal(9, DemandCalculator.DemandUnits(expected));
    }

    [Fact]
    public void Demand_UsesUpdatedWeightAndElasticity()
    {
        var product = Water(price: 48.00m, elasticity: 1.22m);
        var expected = DemandCalculator.ExpectedDemand(product, 0.98m, 0.00m, Stage.Stall);
        Assert.Equal(8.89056m, expected);
        Assert.Equal(9, DemandCalculator.DemandUnits(expected));
        Assert.Equal(9, DemandCalculator.ThresholdUnits(expected, 1.00m));
        Assert.Equal(18, DemandCalculator.TargetUnits(expected, 2.00m));
    }

    [Fact]
    public void Demand_UsesMarketingAndStageTraffic()
    {
        var product = Water();
        var expected = DemandCalculator.ExpectedDemand(product, 1.00m, 1000.00m, Stage.Shop);
        Assert.Equal(23.4m, expected);
        Assert.Equal(23, DemandCalculator.DemandUnits(expected));
    }

    [Fact]
    public void Demand_ClampsPriceFactorAtLowerBound()
    {
        var product = Water(price: 100.00m, elasticity: 2.00m);
        var expected = DemandCalculator.ExpectedDemand(product, 1.00m, 0.00m, Stage.Stall);
        Assert.Equal(2.4m, expected);
        Assert.Equal(2, DemandCalculator.DemandUnits(expected));
    }

    private static Product Water(decimal price = 40.00m, decimal elasticity = 1.20m)
    {
        return new Product
        {
            Id = 1,
            Name = "Вода 0,5 л",
            Category = CategoryCode.Drinks,
            MinStage = 1,
            PurchasePrice = 25.00m,
            BasePrice = 40.00m,
            CurrentPrice = price,
            BaseDemand = 12,
            Elasticity = elasticity
        };
    }
}
