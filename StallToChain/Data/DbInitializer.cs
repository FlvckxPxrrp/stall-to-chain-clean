using Microsoft.EntityFrameworkCore;
using StallToChain.Data.Entities;
using StallToChain.Domain;

namespace StallToChain.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.EnsureCreatedAsync(cancellationToken);

        if (await db.Products.AnyAsync(cancellationToken))
        {
            return;
        }

        var products = GameRules.Catalog
            .Select(template => new Product
            {
                Id = template.Id,
                Name = template.Name,
                Category = template.Category,
                MinStage = template.MinStage,
                PurchasePrice = template.PurchasePrice,
                BasePrice = template.BasePrice,
                CurrentPrice = template.BasePrice,
                BaseDemand = template.BaseDemand,
                Elasticity = GameRules.ElasticityInitial
            })
            .ToList();

        db.Products.AddRange(products);
        db.Stores.Add(new Store
        {
            Id = GameRules.StartingStoreId,
            Name = GameRules.StartingStoreName
        });
        db.GameStates.Add(new GameState
        {
            Id = 1,
            CurrentDay = 1,
            Stage = Stage.Stall,
            StageStartDay = 1,
            MarketingBudget = 0m,
            AutomationEnabled = false,
            TargetStockDays = GameRules.TargetStockInitial,
            ThresholdDays = GameRules.ThresholdInitial,
            WeightDrinks = GameRules.WeightInitial,
            WeightSnacks = GameRules.WeightInitial,
            WeightHome = GameRules.WeightInitial
        });
        db.Operations.Add(new Operation
        {
            GameDay = 0,
            Type = OperationType.InitialCapital,
            Source = OperationSource.Initial,
            Quantity = 0,
            CashDelta = GameRules.InitialCapital,
            StockDelta = 0
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
