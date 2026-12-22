namespace StallToChain.Api;

public sealed class StateDto
{
    public GameDto Game { get; set; } = new();
    public List<StoreDto> Stores { get; set; } = [];
    public List<ProductDto> Products { get; set; } = [];
    public MetricsDto Metrics { get; set; } = new();
    public AdaptationDto Adaptation { get; set; } = new();
    public AutomationDto Automation { get; set; } = new();
}

public sealed class GameDto
{
    public int Day { get; set; }
    public StageDto Stage { get; set; } = new();
    public int StageStartDay { get; set; }
    public decimal StageRevenue { get; set; }
    public decimal MarketingBudget { get; set; }
    public decimal MarketingBudgetMax { get; set; }
    public int GeneratorMaxDays { get; set; }
    public NextStageDto? NextStage { get; set; }
}

public sealed class StageDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int StoreCount { get; set; }
    public decimal RentPerDay { get; set; }
    public decimal TrafficMultiplier { get; set; }
}

public sealed class NextStageDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> Unlocks { get; set; } = [];
    public StageRequirementsDto Requirements { get; set; } = new();
    public bool Ready { get; set; }
}

public sealed class StageRequirementsDto
{
    public decimal StageRevenue { get; set; }
    public decimal Cash { get; set; }
}

public sealed class StoreDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class ProductDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public decimal BasePrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public int BaseDemand { get; set; }
    public decimal Elasticity { get; set; }
    public SignalDto? LastElasticitySignal { get; set; }
    public List<StockByStoreDto> StockByStore { get; set; } = [];
}

public sealed class StockByStoreDto
{
    public int StoreId { get; set; }
    public int Quantity { get; set; }
    public int ExpectedUnits { get; set; }
    public int ThresholdUnits { get; set; }
    public int TargetUnits { get; set; }
}

public sealed class SignalDto
{
    public int Day { get; set; }
    public string Text { get; set; } = string.Empty;
}

public sealed class MetricsDto
{
    public decimal InitialCapital { get; set; }
    public decimal Cash { get; set; }
    public decimal Revenue { get; set; }
    public decimal Purchases { get; set; }
    public decimal Rent { get; set; }
    public decimal Marketing { get; set; }
    public decimal Profit { get; set; }
    public decimal Withdrawn { get; set; }
    public decimal Available { get; set; }
}

public sealed class AdaptationDto
{
    public List<CategoryWeightDto> CategoryWeights { get; set; } = [];
    public SignalDto? WeightsLastSignal { get; set; }
    public ElasticityLimitsDto Elasticity { get; set; } = new();
    public decimal ThresholdDays { get; set; }
    public decimal ThresholdInitialDays { get; set; }
    public decimal ThresholdMinDays { get; set; }
    public decimal ThresholdMaxDays { get; set; }
    public SignalDto? ThresholdLastSignal { get; set; }
}

public sealed class CategoryWeightDto
{
    public string Category { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public decimal Initial { get; set; }
    public decimal Min { get; set; }
    public decimal Max { get; set; }
}

public sealed class ElasticityLimitsDto
{
    public decimal Initial { get; set; }
    public decimal Min { get; set; }
    public decimal Max { get; set; }
}

public sealed class AutomationDto
{
    public bool Enabled { get; set; }
    public decimal TargetStockDays { get; set; }
    public decimal TargetStockMinDays { get; set; }
    public decimal TargetStockMaxDays { get; set; }
    public AutomationRunDto? LastRun { get; set; }
}

public sealed class AutomationRunDto
{
    public int Day { get; set; }
    public int OrdersPlaced { get; set; }
    public int OrdersSkipped { get; set; }
    public string? Message { get; set; }
}

public sealed class ReportDto
{
    public int? Day { get; set; }
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Purchases { get; set; }
    public decimal Rent { get; set; }
    public decimal Marketing { get; set; }
    public decimal Profit { get; set; }
    public decimal Withdrawn { get; set; }
}

public sealed class OperationDto
{
    public long Id { get; set; }
    public int GameDay { get; set; }
    public string Type { get; set; } = string.Empty;
    public int? StoreId { get; set; }
    public string? StoreName { get; set; }
    public int? ProductId { get; set; }
    public string? ProductName { get; set; }
    public int Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal CashDelta { get; set; }
    public int StockDelta { get; set; }
    public string Source { get; set; } = string.Empty;
}

public sealed class OperationsPageDto
{
    public List<OperationDto> Items { get; set; } = [];
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public OperationTotalsDto Totals { get; set; } = new();
}

public sealed class OperationTotalsDto
{
    public decimal CashDelta { get; set; }
    public int StockDelta { get; set; }
}

public sealed class DayActionResponse
{
    public StateDto State { get; set; } = new();
    public DaySummaryDto Summary { get; set; } = new();
}

public sealed class DaySummaryDto
{
    public int DaysRequested { get; set; }
    public int DaysProcessed { get; set; }
    public int? FromDay { get; set; }
    public int? ToDay { get; set; }
    public bool Stopped { get; set; }
    public string? StopMessage { get; set; }
    public int ServedCustomers { get; set; }
    public int LostCustomers { get; set; }
    public int AutoOrdersPlaced { get; set; }
    public int AutoOrdersSkipped { get; set; }
    public string? AutoOrderMessage { get; set; }
    public List<DaySummaryLineDto> Lines { get; set; } = [];
}

public sealed class DaySummaryLineDto
{
    public int StoreId { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int DemandUnits { get; set; }
    public int SoldUnits { get; set; }
    public int LostUnits { get; set; }
    public decimal Revenue { get; set; }
}

public sealed class PurchaseRequest
{
    public int? StoreId { get; set; }
    public int? ProductId { get; set; }
    public int? Quantity { get; set; }
}

public sealed class PriceRequest
{
    public decimal? Price { get; set; }
}

public sealed class MarketingRequest
{
    public decimal? Amount { get; set; }
}

public sealed class AutomationRequest
{
    public bool? Enabled { get; set; }
    public decimal? TargetStockDays { get; set; }
}

public sealed class WithdrawalRequest
{
    public decimal? Amount { get; set; }
}

public sealed class GenerateRequest
{
    public int? Days { get; set; }
}
