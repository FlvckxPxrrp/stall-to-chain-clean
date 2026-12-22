using StallToChain.Domain;

namespace StallToChain.Data.Entities;

public sealed class GameState
{
    public int Id { get; set; }
    public int CurrentDay { get; set; }
    public Stage Stage { get; set; }
    public int StageStartDay { get; set; }
    public decimal MarketingBudget { get; set; }
    public bool AutomationEnabled { get; set; }
    public decimal TargetStockDays { get; set; }
    public decimal ThresholdDays { get; set; }

    public decimal WeightDrinks { get; set; }
    public decimal WeightSnacks { get; set; }
    public decimal WeightHome { get; set; }

    public int? LastWeightDay { get; set; }
    public string? LastWeightMessage { get; set; }
    public int? LastThresholdDay { get; set; }
    public string? LastThresholdMessage { get; set; }

    public int? LastAutoRunDay { get; set; }
    public int LastAutoRunPlaced { get; set; }
    public int LastAutoRunSkipped { get; set; }
    public string? LastAutoRunMessage { get; set; }
}
