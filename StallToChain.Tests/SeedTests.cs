using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StallToChain.Data;
using StallToChain.Data.Entities;
using StallToChain.Domain;
using StallToChain.Tests.TestInfrastructure;
using Xunit;

namespace StallToChain.Tests;

public sealed class SeedTests
{
    [Fact]
    public async Task InitialState_IsSeeded()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var products = await db.Products.OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(6, products.Count);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, products.Select(x => x.Id).ToArray());
        Assert.Equal(
            new[]
            {
                (1, "Вода 0,5 л", CategoryCode.Drinks, 1, 25.00m, 40.00m, 12),
                (2, "Лимонад 0,5 л", CategoryCode.Drinks, 2, 38.00m, 60.00m, 8),
                (3, "Чипсы 100 г", CategoryCode.Snacks, 1, 45.00m, 75.00m, 8),
                (4, "Шоколадный батончик", CategoryCode.Snacks, 2, 30.00m, 50.00m, 6),
                (5, "Салфетки 100 шт.", CategoryCode.Home, 1, 20.00m, 35.00m, 4),
                (6, "Батарейки AA, 2 шт.", CategoryCode.Home, 2, 80.00m, 130.00m, 2)
            },
            products.Select(x => (x.Id, x.Name, x.Category, x.MinStage, x.PurchasePrice, x.BasePrice, x.BaseDemand)).ToArray());

        foreach (var product in products)
        {
            Assert.Equal(product.BasePrice, product.CurrentPrice);
            Assert.Equal(GameRules.ElasticityInitial, product.Elasticity);
            Assert.Null(product.LastElasticityDay);
            Assert.Null(product.LastElasticityMessage);
        }

        var store = await db.Stores.SingleAsync();
        Assert.Equal(GameRules.StartingStoreId, store.Id);
        Assert.Equal(GameRules.StartingStoreName, store.Name);

        var game = await db.GameStates.SingleAsync();
        Assert.Equal(1, game.Id);
        Assert.Equal(1, game.CurrentDay);
        Assert.Equal(Stage.Stall, game.Stage);
        Assert.Equal(1, game.StageStartDay);
        Assert.Equal(0.00m, game.MarketingBudget);
        Assert.False(game.AutomationEnabled);
        Assert.Equal(GameRules.TargetStockInitial, game.TargetStockDays);
        Assert.Equal(GameRules.ThresholdInitial, game.ThresholdDays);
        Assert.Equal(GameRules.WeightInitial, game.WeightDrinks);
        Assert.Equal(GameRules.WeightInitial, game.WeightSnacks);
        Assert.Equal(GameRules.WeightInitial, game.WeightHome);
        Assert.Null(game.LastWeightDay);
        Assert.Null(game.LastWeightMessage);
        Assert.Null(game.LastThresholdDay);
        Assert.Null(game.LastThresholdMessage);
        Assert.Null(game.LastAutoRunDay);
        Assert.Equal(0, game.LastAutoRunPlaced);
        Assert.Equal(0, game.LastAutoRunSkipped);
        Assert.Null(game.LastAutoRunMessage);

        var operation = await db.Operations.SingleAsync();
        Assert.Equal(OperationType.InitialCapital, operation.Type);
        Assert.Equal(OperationSource.Initial, operation.Source);
        Assert.Equal(0, operation.GameDay);
        Assert.Null(operation.StoreId);
        Assert.Null(operation.ProductId);
        Assert.Equal(0, operation.Quantity);
        Assert.Null(operation.UnitPrice);
        Assert.Equal(GameRules.InitialCapital, operation.CashDelta);
        Assert.Equal(0, operation.StockDelta);
    }
}
