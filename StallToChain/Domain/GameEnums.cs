namespace StallToChain.Domain;

public enum Stage
{
    Stall = 1,
    Shop = 2,
    Network = 3
}

public enum OperationType
{
    InitialCapital,
    Purchase,
    Sale,
    Rent,
    Marketing,
    Withdrawal
}

public enum OperationSource
{
    Initial,
    Manual,
    Automation,
    System
}

public enum CategoryCode
{
    Drinks,
    Snacks,
    Home
}

public static class GameCodes
{
    public static string ToApiCode(this Stage stage) => stage switch
    {
        Stage.Stall => "stall",
        Stage.Shop => "shop",
        Stage.Network => "network",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    public static string ToDisplayName(this Stage stage) => stage switch
    {
        Stage.Stall => "Ларёк",
        Stage.Shop => "Магазин",
        Stage.Network => "Торговая сеть",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    public static string ToApiCode(this CategoryCode category) => category switch
    {
        CategoryCode.Drinks => "drinks",
        CategoryCode.Snacks => "snacks",
        CategoryCode.Home => "home",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static string ToDisplayName(this CategoryCode category) => category switch
    {
        CategoryCode.Drinks => "Напитки",
        CategoryCode.Snacks => "Снеки",
        CategoryCode.Home => "Товары для дома",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static string ToApiCode(this OperationType type) => type switch
    {
        OperationType.InitialCapital => "initialCapital",
        OperationType.Purchase => "purchase",
        OperationType.Sale => "sale",
        OperationType.Rent => "rent",
        OperationType.Marketing => "marketing",
        OperationType.Withdrawal => "withdrawal",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static string ToApiCode(this OperationSource source) => source switch
    {
        OperationSource.Initial => "initial",
        OperationSource.Manual => "manual",
        OperationSource.Automation => "automation",
        OperationSource.System => "system",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null)
    };
}
