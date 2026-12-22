using Microsoft.EntityFrameworkCore;
using StallToChain.Api;
using StallToChain.Data;
using StallToChain.Data.Entities;

namespace StallToChain.Domain;

public sealed record LedgerTotals(
    decimal InitialCapital,
    decimal Cash,
    decimal Revenue,
    decimal Purchases,
    decimal Rent,
    decimal Marketing,
    decimal Profit,
    decimal Withdrawn,
    decimal Available);

public sealed record PeriodTotals(
    decimal Revenue,
    decimal Purchases,
    decimal Rent,
    decimal Marketing,
    decimal Profit,
    decimal Withdrawn);

public sealed class OperationQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public OperationType? Type { get; init; }
    public int? StoreId { get; init; }
    public int? ProductId { get; init; }
    public int? Day { get; init; }
    public OperationSource? Source { get; init; }
    public string? Q { get; init; }
}

public sealed class Ledger
{
    private readonly AppDbContext _db;

    public Ledger(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<Operation>> LoadOperationsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Operations
            .AsNoTracking()
            .Include(x => x.Store)
            .Include(x => x.Product)
            .OrderBy(x => x.GameDay)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public static LedgerTotals CalculateTotals(IEnumerable<Operation> operations)
    {
        decimal initialCapital = 0m;
        decimal cash = 0m;
        decimal revenue = 0m;
        decimal purchases = 0m;
        decimal rent = 0m;
        decimal marketing = 0m;
        decimal withdrawn = 0m;

        foreach (var operation in operations)
        {
            cash += operation.CashDelta;

            switch (operation.Type)
            {
                case OperationType.InitialCapital:
                    initialCapital += operation.CashDelta;
                    break;
                case OperationType.Purchase:
                    purchases += -operation.CashDelta;
                    break;
                case OperationType.Sale:
                    revenue += operation.CashDelta;
                    break;
                case OperationType.Rent:
                    rent += -operation.CashDelta;
                    break;
                case OperationType.Marketing:
                    marketing += -operation.CashDelta;
                    break;
                case OperationType.Withdrawal:
                    withdrawn += -operation.CashDelta;
                    break;
            }
        }

        var profit = revenue - purchases - rent - marketing;
        var available = Math.Max(0m, profit - withdrawn);

        return new LedgerTotals(
            initialCapital,
            cash,
            revenue,
            purchases,
            rent,
            marketing,
            profit,
            withdrawn,
            available);
    }

    public static PeriodTotals CalculatePeriodTotals(IEnumerable<Operation> operations, int? day = null)
    {
        decimal revenue = 0m;
        decimal purchases = 0m;
        decimal rent = 0m;
        decimal marketing = 0m;
        decimal withdrawn = 0m;

        foreach (var operation in operations)
        {
            if (day.HasValue && operation.GameDay != day.Value)
            {
                continue;
            }

            switch (operation.Type)
            {
                case OperationType.Purchase:
                    purchases += -operation.CashDelta;
                    break;
                case OperationType.Sale:
                    revenue += operation.CashDelta;
                    break;
                case OperationType.Rent:
                    rent += -operation.CashDelta;
                    break;
                case OperationType.Marketing:
                    marketing += -operation.CashDelta;
                    break;
                case OperationType.Withdrawal:
                    withdrawn += -operation.CashDelta;
                    break;
            }
        }

        return new PeriodTotals(
            revenue,
            purchases,
            rent,
            marketing,
            revenue - purchases - rent - marketing,
            withdrawn);
    }

    public static Dictionary<(int StoreId, int ProductId), int> CalculateStock(IEnumerable<Operation> operations)
    {
        var result = new Dictionary<(int StoreId, int ProductId), int>();

        foreach (var operation in operations)
        {
            if (operation.StoreId is not int storeId || operation.ProductId is not int productId)
            {
                continue;
            }

            var key = (storeId, productId);
            result[key] = result.GetValueOrDefault(key) + operation.StockDelta;
        }

        return result;
    }

    public static decimal CalculateStageRevenue(IEnumerable<Operation> operations, int stageStartDay)
    {
        return operations
            .Where(x => x.Type == OperationType.Sale && x.GameDay >= stageStartDay)
            .Sum(x => x.CashDelta);
    }

    public async Task<ReportDto> GetReportAsync(
        int? day,
        int currentDay,
        CancellationToken cancellationToken = default)
    {
        if (day.HasValue && (day.Value < 1 || day.Value > currentDay))
        {
            throw GameException.Validation(
                "day",
                $"День должен быть в диапазоне 1..{currentDay}.",
                new Dictionary<string, object?>
                {
                    ["min"] = 1,
                    ["max"] = currentDay
                });
        }

        var operations = await LoadOperationsAsync(cancellationToken);
        var totals = CalculatePeriodTotals(operations, day);

        return new ReportDto
        {
            Day = day,
            Label = day.HasValue ? $"День {day.Value}" : "Всё время",
            Revenue = totals.Revenue,
            Purchases = totals.Purchases,
            Rent = totals.Rent,
            Marketing = totals.Marketing,
            Profit = totals.Profit,
            Withdrawn = totals.Withdrawn
        };
    }

    public async Task<OperationsPageDto> GetOperationsPageAsync(
        OperationQuery query,
        int currentDay,
        CancellationToken cancellationToken = default)
    {
        if (query.Page < 1)
        {
            throw GameException.Validation("page", "Номер страницы должен быть не меньше 1.");
        }

        if (query.PageSize is < 1 or > 100)
        {
            throw GameException.Validation("pageSize", "Размер страницы должен быть в диапазоне 1..100.");
        }

        if (query.StoreId is < 0)
        {
            throw GameException.Validation("storeId", "storeId не может быть отрицательным.");
        }

        if (query.ProductId is < 1)
        {
            throw GameException.Validation("productId", "productId должен быть положительным.");
        }

        if (query.Day is < 0 || query.Day > currentDay)
        {
            throw GameException.Validation(
                "day",
                $"День должен быть в диапазоне 0..{currentDay}.",
                new Dictionary<string, object?>
                {
                    ["min"] = 0,
                    ["max"] = currentDay
                });
        }

        var operations = await LoadOperationsAsync(cancellationToken);
        IEnumerable<Operation> filtered = operations;

        if (query.Type.HasValue)
        {
            filtered = filtered.Where(x => x.Type == query.Type.Value);
        }

        if (query.Source.HasValue)
        {
            filtered = filtered.Where(x => x.Source == query.Source.Value);
        }

        if (query.StoreId.HasValue)
        {
            var storeId = query.StoreId.Value;
            filtered = storeId == 0
                ? filtered.Where(x => x.StoreId == null)
                : filtered.Where(x => x.StoreId == storeId);
        }

        if (query.ProductId.HasValue)
        {
            filtered = filtered.Where(x => x.ProductId == query.ProductId.Value);
        }

        if (query.Day.HasValue)
        {
            filtered = filtered.Where(x => x.GameDay == query.Day.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var search = query.Q.Trim();
            filtered = filtered.Where(x =>
                (x.Store?.Name?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Product?.Name?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var matched = filtered.ToList();
        var total = matched.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (decimal)query.PageSize));
        var page = Math.Min(query.Page, totalPages);
        var sortKey = matched
            .OrderByDescending(x => x.GameDay)
            .ThenByDescending(x => x.Id)
            .ToList();

        return new OperationsPageDto
        {
            Items = sortKey
                .Skip((page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToDto)
                .ToList(),
            Page = page,
            PageSize = query.PageSize,
            Total = total,
            TotalPages = totalPages,
            Totals = new OperationTotalsDto
            {
                CashDelta = matched.Sum(x => x.CashDelta),
                StockDelta = matched.Sum(x => x.StockDelta)
            }
        };
    }

    private static OperationDto ToDto(Operation operation)
    {
        return new OperationDto
        {
            Id = operation.Id,
            GameDay = operation.GameDay,
            Type = operation.Type.ToApiCode(),
            StoreId = operation.StoreId,
            StoreName = operation.Store?.Name,
            ProductId = operation.ProductId,
            ProductName = operation.Product?.Name,
            Quantity = operation.Quantity,
            UnitPrice = operation.UnitPrice,
            CashDelta = operation.CashDelta,
            StockDelta = operation.StockDelta,
            Source = operation.Source.ToApiCode()
        };
    }
}
