using System.Globalization;
using StallToChain.Data.Entities;

namespace StallToChain.Domain;

public static class AdaptationEngine
{
    public static void UpdateWeights(
        GameState game,
        IReadOnlyList<Product> activeProducts,
        IReadOnlyDictionary<CategoryCode, int> soldByCategory,
        int day)
    {
        var totalSold = soldByCategory.Values.Sum();
        if (totalSold <= 0)
        {
            return;
        }

        var baseByCategory = GameRules.CategoryOrder.ToDictionary(
            category => category,
            category => activeProducts.Where(product => product.Category == category).Sum(product => product.BaseDemand));
        var baseTotal = baseByCategory.Values.Sum();
        if (baseTotal <= 0)
        {
            return;
        }

        var parts = new List<string>();
        foreach (var category in GameRules.CategoryOrder)
        {
            var actualShare = soldByCategory.GetValueOrDefault(category) / (decimal)totalSold;
            var baseShare = baseByCategory[category] / (decimal)baseTotal;
            var oldWeight = GameRules.GetWeight(game, category);
            var newWeight = oldWeight;

            if (actualShare - baseShare > GameRules.WeightDeadband)
            {
                newWeight = oldWeight + GameRules.WeightStep;
            }
            else if (baseShare - actualShare > GameRules.WeightDeadband)
            {
                newWeight = oldWeight - GameRules.WeightStep;
            }

            newWeight = ClampAndRound(newWeight, GameRules.WeightMin, GameRules.WeightMax);
            GameRules.SetWeight(game, category, newWeight);

            parts.Add(
                $"{category.ToDisplayName()}: {Percent(actualShare)} / база {Percent(baseShare)} → {Format2(oldWeight)}→{Format2(newWeight)}");
        }

        game.LastWeightDay = day;
        game.LastWeightMessage = $"День {day}: {string.Join("; ", parts)}.";
    }

    public static void UpdateElasticity(
        IReadOnlyList<Product> activeProducts,
        IReadOnlyList<Store> stores,
        IReadOnlyDictionary<(int StoreId, int ProductId), int> stockBeforeSales,
        IReadOnlyDictionary<(int StoreId, int ProductId), int> stockAfterSales,
        int day)
    {
        foreach (var product in activeProducts)
        {
            if (product.CurrentPrice <= product.BasePrice)
            {
                continue;
            }

            var eligibleStores = stores
                .Where(store => stockBeforeSales.GetValueOrDefault((store.Id, product.Id)) > 0)
                .ToList();

            if (eligibleStores.Count == 0)
            {
                continue;
            }

            var allSoldOut = eligibleStores.All(store =>
                stockAfterSales.GetValueOrDefault((store.Id, product.Id)) == 0);
            var leftover = eligibleStores.Sum(store =>
                stockAfterSales.GetValueOrDefault((store.Id, product.Id)));

            var oldValue = product.Elasticity;
            var newValue = oldValue + (allSoldOut ? -GameRules.ElasticityStep : GameRules.ElasticityStep);
            newValue = ClampAndRound(newValue, GameRules.ElasticityMin, GameRules.ElasticityMax);
            product.Elasticity = newValue;
            product.LastElasticityDay = day;
            product.LastElasticityMessage = allSoldOut
                ? $"День {day}: цена {Format2(product.CurrentPrice)} выше базовой {Format2(product.BasePrice)}, распродано → E {Format2(oldValue)}→{Format2(newValue)}."
                : $"День {day}: цена {Format2(product.CurrentPrice)} выше базовой {Format2(product.BasePrice)}, остаток {leftover} шт. → E {Format2(oldValue)}→{Format2(newValue)}.";
        }
    }

    public static void UpdateThreshold(
        GameState game,
        bool automationEnabledAtStart,
        bool hasEligibleStock,
        bool anyEmptyShelf,
        int day)
    {
        if (!automationEnabledAtStart || !hasEligibleStock)
        {
            return;
        }

        var oldValue = game.ThresholdDays;
        var newValue = oldValue + (anyEmptyShelf ? GameRules.ThresholdIncrease : -GameRules.ThresholdDecrease);
        newValue = ClampAndRound(newValue, GameRules.ThresholdMin, GameRules.ThresholdMax);
        game.ThresholdDays = newValue;
        game.LastThresholdDay = day;
        game.LastThresholdMessage = $"День {day}: {(anyEmptyShelf ? "полка опустела" : "опустевших полок нет")} → K {Format2(oldValue)}→{Format2(newValue)}.";
    }

    public static void Reset(GameState game, IReadOnlyList<Product> allProducts, int day)
    {
        game.WeightDrinks = GameRules.WeightInitial;
        game.WeightSnacks = GameRules.WeightInitial;
        game.WeightHome = GameRules.WeightInitial;
        game.ThresholdDays = GameRules.ThresholdInitial;
        game.LastWeightDay = day;
        game.LastWeightMessage = "Сброшено вручную";
        game.LastThresholdDay = day;
        game.LastThresholdMessage = "Сброшено вручную";

        foreach (var product in allProducts)
        {
            product.Elasticity = GameRules.ElasticityInitial;
            product.LastElasticityDay = day;
            product.LastElasticityMessage = "Сброшено вручную";
        }
    }

    private static decimal ClampAndRound(decimal value, decimal min, decimal max)
    {
        return Math.Round(Math.Clamp(value, min, max), 2, MidpointRounding.AwayFromZero);
    }

    private static string Format2(decimal value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static string Percent(decimal value)
    {
        return (value * 100m).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + "%";
    }
}
