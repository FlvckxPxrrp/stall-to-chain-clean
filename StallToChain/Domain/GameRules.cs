using StallToChain.Data.Entities;

namespace StallToChain.Domain;

public static class GameRules
{
    public const decimal InitialCapital = 10_000.00m;
    public const decimal MarketingBudgetMax = 1_000.00m;
    public const decimal MarketingEffect = 0.30m;
    public const int GeneratorMaxDays = 60;

    public const decimal PriceFactorMin = 0.20m;
    public const decimal PriceFactorMax = 1.80m;

    public const decimal ElasticityInitial = 1.20m;
    public const decimal ElasticityMin = 0.60m;
    public const decimal ElasticityMax = 2.00m;
    public const decimal ElasticityStep = 0.02m;

    public const decimal WeightInitial = 1.00m;
    public const decimal WeightMin = 0.70m;
    public const decimal WeightMax = 1.30m;
    public const decimal WeightStep = 0.02m;
    public const decimal WeightDeadband = 0.03m;

    public const decimal ThresholdInitial = 1.00m;
    public const decimal ThresholdMin = 0.50m;
    public const decimal ThresholdMax = 2.00m;
    public const decimal ThresholdIncrease = 0.10m;
    public const decimal ThresholdDecrease = 0.01m;

    public const decimal TargetStockInitial = 2.00m;
    public const decimal TargetStockMin = 2.00m;
    public const decimal TargetStockMax = 7.00m;

    public const int StartingStoreId = 1;
    public const string StartingStoreName = "Ларёк";
    public const string ShopStoreName = "Магазин";
    public const string NetworkMainStoreName = "Магазин №1";
    public const string NetworkSecondStoreName = "Магазин №2";
    public const string NetworkThirdStoreName = "Магазин №3";

    public static readonly IReadOnlyList<CategoryCode> CategoryOrder =
    [
        CategoryCode.Drinks,
        CategoryCode.Snacks,
        CategoryCode.Home
    ];

    public static readonly IReadOnlyList<ProductTemplate> Catalog =
    [
        new(1, "Вода 0,5 л", CategoryCode.Drinks, 1, 25.00m, 40.00m, 12),
        new(2, "Лимонад 0,5 л", CategoryCode.Drinks, 2, 38.00m, 60.00m, 8),
        new(3, "Чипсы 100 г", CategoryCode.Snacks, 1, 45.00m, 75.00m, 8),
        new(4, "Шоколадный батончик", CategoryCode.Snacks, 2, 30.00m, 50.00m, 6),
        new(5, "Салфетки 100 шт.", CategoryCode.Home, 1, 20.00m, 35.00m, 4),
        new(6, "Батарейки AA, 2 шт.", CategoryCode.Home, 2, 80.00m, 130.00m, 2)
    ];

    public static StageInfo GetStageInfo(Stage stage) => stage switch
    {
        Stage.Stall => new StageInfo(Stage.Stall, "stall", "Ларёк", 150.00m, 1.00m),
        Stage.Shop => new StageInfo(Stage.Shop, "shop", "Магазин", 500.00m, 1.50m),
        Stage.Network => new StageInfo(Stage.Network, "network", "Торговая сеть", 1_200.00m, 1.50m),
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    public static Stage? GetNextStage(Stage stage) => stage switch
    {
        Stage.Stall => Stage.Shop,
        Stage.Shop => Stage.Network,
        Stage.Network => null,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    public static (decimal StageRevenue, decimal Cash) GetNextStageRequirements(Stage nextStage) => nextStage switch
    {
        Stage.Shop => (8_000.00m, 12_000.00m),
        Stage.Network => (15_000.00m, 15_000.00m),
        _ => throw new ArgumentOutOfRangeException(nameof(nextStage), nextStage, null)
    };

    public static IReadOnlyList<string> GetNextStageUnlocks(Stage nextStage) => nextStage switch
    {
        Stage.Shop =>
        [
            "3 новых товара: Лимонад 0,5 л, Шоколадный батончик, Батарейки AA, 2 шт.",
            "Множитель спроса 1,5",
            "Аренда 500,00 ₽ в день"
        ],
        Stage.Network =>
        [
            "Ещё 2 магазина (всего 3)",
            "Аренда 1 200,00 ₽ в день"
        ],
        _ => Array.Empty<string>()
    };

    public static decimal GetWeight(GameState game, CategoryCode category) => category switch
    {
        CategoryCode.Drinks => game.WeightDrinks,
        CategoryCode.Snacks => game.WeightSnacks,
        CategoryCode.Home => game.WeightHome,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static void SetWeight(GameState game, CategoryCode category, decimal value)
    {
        switch (category)
        {
            case CategoryCode.Drinks:
                game.WeightDrinks = value;
                break;
            case CategoryCode.Snacks:
                game.WeightSnacks = value;
                break;
            case CategoryCode.Home:
                game.WeightHome = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(category), category, null);
        }
    }

    public static decimal GetMinPrice(Product product) => RoundMoney(product.PurchasePrice + 0.01m);

    public static decimal GetMaxPrice(Product product) => RoundMoney(product.BasePrice * 2.00m);

    public static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static bool HasAtMostTwoDecimals(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero) == value;
}

public sealed record ProductTemplate(
    int Id,
    string Name,
    CategoryCode Category,
    int MinStage,
    decimal PurchasePrice,
    decimal BasePrice,
    int BaseDemand);

public sealed record StageInfo(
    Stage Stage,
    string Code,
    string Name,
    decimal RentPerDay,
    decimal TrafficMultiplier);
