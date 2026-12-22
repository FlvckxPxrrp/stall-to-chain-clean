using StallToChain.Data.Entities;
using StallToChain.Domain;

namespace StallToChain.Api;

public static class StateMapper
{
    public static StateDto Build(
        GameState game,
        IReadOnlyList<Product> allProducts,
        IReadOnlyList<Store> allStores,
        LedgerTotals totals,
        IReadOnlyDictionary<(int StoreId, int ProductId), int> stockByStoreProduct,
        decimal stageRevenue)
    {
        var stores = allStores.OrderBy(store => store.Id).ToList();
        var activeProducts = allProducts
            .Where(product => product.MinStage <= (int)game.Stage)
            .OrderBy(product => product.Id)
            .ToList();
        var stageInfo = GameRules.GetStageInfo(game.Stage);
        var nextStage = GameRules.GetNextStage(game.Stage);

        NextStageDto? nextStageDto = null;
        if (nextStage.HasValue)
        {
            var nextInfo = GameRules.GetStageInfo(nextStage.Value);
            var requirements = GameRules.GetNextStageRequirements(nextStage.Value);
            nextStageDto = new NextStageDto
            {
                Code = nextInfo.Code,
                Name = nextInfo.Name,
                Unlocks = GameRules.GetNextStageUnlocks(nextStage.Value).ToList(),
                Requirements = new StageRequirementsDto
                {
                    StageRevenue = requirements.StageRevenue,
                    Cash = requirements.Cash
                },
                Ready = stageRevenue >= requirements.StageRevenue && totals.Cash >= requirements.Cash
            };
        }

        return new StateDto
        {
            Game = new GameDto
            {
                Day = game.CurrentDay,
                Stage = new StageDto
                {
                    Code = stageInfo.Code,
                    Name = stageInfo.Name,
                    StoreCount = stores.Count,
                    RentPerDay = stageInfo.RentPerDay,
                    TrafficMultiplier = stageInfo.TrafficMultiplier
                },
                StageStartDay = game.StageStartDay,
                StageRevenue = stageRevenue,
                MarketingBudget = game.MarketingBudget,
                MarketingBudgetMax = GameRules.MarketingBudgetMax,
                GeneratorMaxDays = GameRules.GeneratorMaxDays,
                NextStage = nextStageDto
            },
            Stores = stores
                .Select(store => new StoreDto { Id = store.Id, Name = store.Name })
                .ToList(),
            Products = activeProducts
                .Select(product => BuildProduct(game, product, stores, stockByStoreProduct))
                .ToList(),
            Metrics = new MetricsDto
            {
                InitialCapital = totals.InitialCapital,
                Cash = totals.Cash,
                Revenue = totals.Revenue,
                Purchases = totals.Purchases,
                Rent = totals.Rent,
                Marketing = totals.Marketing,
                Profit = totals.Profit,
                Withdrawn = totals.Withdrawn,
                Available = totals.Available
            },
            Adaptation = new AdaptationDto
            {
                CategoryWeights = GameRules.CategoryOrder
                    .Select(category => new CategoryWeightDto
                    {
                        Category = category.ToApiCode(),
                        Name = category.ToDisplayName(),
                        Weight = GameRules.GetWeight(game, category),
                        Initial = GameRules.WeightInitial,
                        Min = GameRules.WeightMin,
                        Max = GameRules.WeightMax
                    })
                    .ToList(),
                WeightsLastSignal = ToSignal(game.LastWeightDay, game.LastWeightMessage),
                Elasticity = new ElasticityLimitsDto
                {
                    Initial = GameRules.ElasticityInitial,
                    Min = GameRules.ElasticityMin,
                    Max = GameRules.ElasticityMax
                },
                ThresholdDays = game.ThresholdDays,
                ThresholdInitialDays = GameRules.ThresholdInitial,
                ThresholdMinDays = GameRules.ThresholdMin,
                ThresholdMaxDays = GameRules.ThresholdMax,
                ThresholdLastSignal = ToSignal(game.LastThresholdDay, game.LastThresholdMessage)
            },
            Automation = new AutomationDto
            {
                Enabled = game.AutomationEnabled,
                TargetStockDays = game.TargetStockDays,
                TargetStockMinDays = GameRules.TargetStockMin,
                TargetStockMaxDays = GameRules.TargetStockMax,
                LastRun = game.LastAutoRunDay.HasValue
                    ? new AutomationRunDto
                    {
                        Day = game.LastAutoRunDay.Value,
                        OrdersPlaced = game.LastAutoRunPlaced,
                        OrdersSkipped = game.LastAutoRunSkipped,
                        Message = game.LastAutoRunMessage
                    }
                    : null
            }
        };
    }

    private static ProductDto BuildProduct(
        GameState game,
        Product product,
        IReadOnlyList<Store> stores,
        IReadOnlyDictionary<(int StoreId, int ProductId), int> stockByStoreProduct)
    {
        var weight = GameRules.GetWeight(game, product.Category);
        var expectedRaw = DemandCalculator.ExpectedDemand(
            product,
            weight,
            game.MarketingBudget,
            game.Stage);
        var expectedUnits = DemandCalculator.DemandUnits(expectedRaw);
        var thresholdUnits = DemandCalculator.ThresholdUnits(expectedRaw, game.ThresholdDays);
        var targetUnits = DemandCalculator.TargetUnits(expectedRaw, game.TargetStockDays);

        return new ProductDto
        {
            Id = product.Id,
            Name = product.Name,
            Category = product.Category.ToApiCode(),
            CategoryName = product.Category.ToDisplayName(),
            PurchasePrice = product.PurchasePrice,
            BasePrice = product.BasePrice,
            CurrentPrice = product.CurrentPrice,
            MinPrice = GameRules.GetMinPrice(product),
            MaxPrice = GameRules.GetMaxPrice(product),
            BaseDemand = product.BaseDemand,
            Elasticity = product.Elasticity,
            LastElasticitySignal = ToSignal(product.LastElasticityDay, product.LastElasticityMessage),
            StockByStore = stores
                .Select(store => new StockByStoreDto
                {
                    StoreId = store.Id,
                    Quantity = stockByStoreProduct.GetValueOrDefault((store.Id, product.Id)),
                    ExpectedUnits = expectedUnits,
                    ThresholdUnits = thresholdUnits,
                    TargetUnits = targetUnits
                })
                .ToList()
        };
    }

    private static SignalDto? ToSignal(int? day, string? message)
    {
        return day.HasValue && message is not null
            ? new SignalDto { Day = day.Value, Text = message }
            : null;
    }
}
