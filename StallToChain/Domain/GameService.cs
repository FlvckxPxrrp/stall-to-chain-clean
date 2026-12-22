using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StallToChain.Api;
using StallToChain.Data;
using StallToChain.Data.Entities;

namespace StallToChain.Domain;

public sealed class GameService
{
    private readonly AppDbContext _db;
    private readonly Ledger _ledger;

    public GameService(AppDbContext db, Ledger ledger)
    {
        _db = db;
        _ledger = ledger;
    }

    public async Task<StateDto> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.AsNoTracking().SingleAsync(cancellationToken);
        var products = await _db.Products.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var stores = await _db.Stores.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var totals = Ledger.CalculateTotals(operations);
        var stock = Ledger.CalculateStock(operations);
        var stageRevenue = Ledger.CalculateStageRevenue(operations, game.StageStartDay);

        return StateMapper.Build(game, products, stores, totals, stock, stageRevenue);
    }

    public async Task<StateDto> PurchaseAsync(
        int storeId,
        int productId,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
        {
            throw GameException.Validation("quantity", "Количество должно быть целым числом больше 0.");
        }

        if (storeId < 1)
        {
            throw GameException.Validation("storeId", "storeId должен быть положительным.");
        }

        if (productId < 1)
        {
            throw GameException.Validation("productId", "productId должен быть положительным.");
        }

        var game = await _db.GameStates.SingleAsync(cancellationToken);
        if (!await _db.Stores.AnyAsync(x => x.Id == storeId, cancellationToken))
        {
            throw GameException.NotFound("store", storeId, $"Магазин {storeId} не найден.");
        }

        var product = await _db.Products.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw GameException.NotFound("product", productId, $"Товар {productId} не найден.");
        EnsureAvailable(product, game);

        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var cash = Ledger.CalculateTotals(operations).Cash;
        var cost = GameRules.RoundMoney(product.PurchasePrice * quantity);
        if (cash < cost)
        {
            throw GameException.InsufficientFunds(cost, cash);
        }

        _db.Operations.Add(new Operation
        {
            GameDay = game.CurrentDay,
            Type = OperationType.Purchase,
            Source = OperationSource.Manual,
            StoreId = storeId,
            ProductId = productId,
            Quantity = quantity,
            UnitPrice = product.PurchasePrice,
            CashDelta = -cost,
            StockDelta = quantity
        });

        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<StateDto> SetPriceAsync(
        int productId,
        decimal price,
        CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var product = await _db.Products.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw GameException.NotFound("product", productId, $"Товар {productId} не найден.");
        EnsureAvailable(product, game);

        if (!GameRules.HasAtMostTwoDecimals(price))
        {
            throw GameException.Validation("price", "Цена должна иметь не более двух знаков после запятой.");
        }

        var minPrice = GameRules.GetMinPrice(product);
        var maxPrice = GameRules.GetMaxPrice(product);
        if (price < minPrice || price > maxPrice)
        {
            throw GameException.Validation(
                "price",
                $"Цена должна быть в диапазоне {FormatMoney(minPrice)}–{FormatMoney(maxPrice)}.",
                new Dictionary<string, object?>
                {
                    ["min"] = minPrice,
                    ["max"] = maxPrice
                });
        }

        product.CurrentPrice = price;
        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<StateDto> SetMarketingAsync(
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        if (!GameRules.HasAtMostTwoDecimals(amount) || amount < 0m || amount > GameRules.MarketingBudgetMax)
        {
            throw GameException.Validation(
                "amount",
                $"Маркетинговый бюджет должен быть в диапазоне 0,00–{FormatMoney(GameRules.MarketingBudgetMax)} и иметь не более двух знаков после запятой.",
                new Dictionary<string, object?>
                {
                    ["min"] = 0m,
                    ["max"] = GameRules.MarketingBudgetMax
                });
        }

        var game = await _db.GameStates.SingleAsync(cancellationToken);
        game.MarketingBudget = amount;
        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<StateDto> SetAutomationAsync(
        bool enabled,
        decimal targetStockDays,
        CancellationToken cancellationToken = default)
    {
        if (!GameRules.HasAtMostTwoDecimals(targetStockDays)
            || targetStockDays < GameRules.TargetStockMin
            || targetStockDays > GameRules.TargetStockMax)
        {
            throw GameException.Validation(
                "targetStockDays",
                $"Целевой запас должен быть в диапазоне {GameRules.TargetStockMin:0.00}–{GameRules.TargetStockMax:0.00} дня и иметь не более двух знаков после запятой.",
                new Dictionary<string, object?>
                {
                    ["min"] = GameRules.TargetStockMin,
                    ["max"] = GameRules.TargetStockMax
                });
        }

        var game = await _db.GameStates.SingleAsync(cancellationToken);
        game.AutomationEnabled = enabled;
        game.TargetStockDays = targetStockDays;
        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<StateDto> WithdrawAsync(
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        if (!GameRules.HasAtMostTwoDecimals(amount) || amount <= 0m)
        {
            throw GameException.Validation("amount", "Сумма вывода должна быть больше 0 и иметь не более двух знаков после запятой.");
        }

        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var totals = Ledger.CalculateTotals(operations);
        if (amount > totals.Available)
        {
            throw GameException.WithdrawalUnavailable(amount, totals.Available);
        }

        _db.Operations.Add(new Operation
        {
            GameDay = game.CurrentDay,
            Type = OperationType.Withdrawal,
            Source = OperationSource.Manual,
            Quantity = 0,
            CashDelta = -amount,
            StockDelta = 0
        });

        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<DayActionResponse> CloseDayAsync(CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var products = await _db.Products.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var stores = await _db.Stores.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var cash = Ledger.CalculateTotals(operations).Cash;
        var stock = Ledger.CalculateStock(operations);
        var budget = game.MarketingBudget;

        if (budget > 0m && cash < budget)
        {
            throw GameException.MarketingUnaffordable(budget, cash);
        }

        var processedDay = game.CurrentDay;
        var summary = new DaySummaryAccumulator
        {
            DaysRequested = 1
        };

        ProcessDay(game, products, stores, budget, ref cash, stock, summary, processedDay);
        summary.DaysProcessed = 1;
        summary.FromDay = processedDay;
        summary.ToDay = processedDay;
        game.CurrentDay++;

        var state = await SaveAndGetStateAsync(cancellationToken);
        return new DayActionResponse
        {
            State = state,
            Summary = summary.ToSummary()
        };
    }

    public async Task<DayActionResponse> GenerateDaysAsync(
        int days,
        CancellationToken cancellationToken = default)
    {
        if (days < 1 || days > GameRules.GeneratorMaxDays)
        {
            throw GameException.Validation(
                "days",
                $"Количество дней должно быть в диапазоне 1–{GameRules.GeneratorMaxDays}.",
                new Dictionary<string, object?>
                {
                    ["min"] = 1,
                    ["max"] = GameRules.GeneratorMaxDays
                });
        }

        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var products = await _db.Products.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var stores = await _db.Stores.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var cash = Ledger.CalculateTotals(operations).Cash;
        var stock = Ledger.CalculateStock(operations);
        var budget = game.MarketingBudget;
        var summary = new DaySummaryAccumulator
        {
            DaysRequested = days
        };

        for (var index = 0; index < days; index++)
        {
            if (budget > 0m && cash < budget)
            {
                summary.Stopped = true;
                summary.StopMessage =
                    $"День {game.CurrentDay}: недостаточно денег на маркетинг (нужно {FormatMoney(budget)}, доступно {FormatMoney(cash)}).";
                break;
            }

            var processedDay = game.CurrentDay;
            ProcessDay(game, products, stores, budget, ref cash, stock, summary, processedDay);
            summary.DaysProcessed++;
            summary.FromDay ??= processedDay;
            summary.ToDay = processedDay;
            game.CurrentDay++;
        }

        var state = await SaveAndGetStateAsync(cancellationToken);
        return new DayActionResponse
        {
            State = state,
            Summary = summary.ToSummary()
        };
    }

    public async Task<StateDto> AdvanceStageAsync(CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var stores = await _db.Stores.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var operations = await _ledger.LoadOperationsAsync(cancellationToken);
        var totals = Ledger.CalculateTotals(operations);
        var stageRevenue = Ledger.CalculateStageRevenue(operations, game.StageStartDay);
        var nextStage = GameRules.GetNextStage(game.Stage);

        if (!nextStage.HasValue)
        {
            throw GameException.StageUnavailable("Следующего этапа нет.");
        }

        var requirements = GameRules.GetNextStageRequirements(nextStage.Value);
        if (stageRevenue < requirements.StageRevenue || totals.Cash < requirements.Cash)
        {
            throw GameException.StageUnavailable(
                "Условия перехода не выполнены.",
                new Dictionary<string, object?>
                {
                    ["requiredStageRevenue"] = requirements.StageRevenue,
                    ["requiredCash"] = requirements.Cash,
                    ["stageRevenue"] = stageRevenue,
                    ["cash"] = totals.Cash
                });
        }

        var mainStore = stores.SingleOrDefault(x => x.Id == GameRules.StartingStoreId)
            ?? throw new InvalidOperationException("Основной магазин не найден.");

        if (game.Stage == Stage.Stall)
        {
            mainStore.Name = GameRules.ShopStoreName;
        }
        else
        {
            mainStore.Name = GameRules.NetworkMainStoreName;
            var nextStoreId = stores.Max(x => x.Id) + 1;
            _db.Stores.Add(new Store
            {
                Id = nextStoreId,
                Name = GameRules.NetworkSecondStoreName
            });
            _db.Stores.Add(new Store
            {
                Id = nextStoreId + 1,
                Name = GameRules.NetworkThirdStoreName
            });
        }

        game.Stage = nextStage.Value;
        game.StageStartDay = game.CurrentDay;
        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<StateDto> ResetAdaptationAsync(CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.SingleAsync(cancellationToken);
        var products = await _db.Products.OrderBy(x => x.Id).ToListAsync(cancellationToken);
        AdaptationEngine.Reset(game, products, game.CurrentDay);
        return await SaveAndGetStateAsync(cancellationToken);
    }

    public async Task<ReportDto> GetReportAsync(
        int? day,
        CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.AsNoTracking().SingleAsync(cancellationToken);
        return await _ledger.GetReportAsync(day, game.CurrentDay, cancellationToken);
    }

    public async Task<OperationsPageDto> GetOperationsPageAsync(
        OperationQuery query,
        CancellationToken cancellationToken = default)
    {
        var game = await _db.GameStates.AsNoTracking().SingleAsync(cancellationToken);
        return await _ledger.GetOperationsPageAsync(query, game.CurrentDay, cancellationToken);
    }

    private async Task<StateDto> SaveAndGetStateAsync(CancellationToken cancellationToken)
    {
        await _db.SaveChangesAsync(cancellationToken);
        _db.ChangeTracker.Clear();
        return await GetStateAsync(cancellationToken);
    }

    private static void EnsureAvailable(Product product, GameState game)
    {
        if (product.MinStage > (int)game.Stage)
        {
            throw GameException.ProductUnavailable(product.Id);
        }
    }

    private void ProcessDay(
        GameState game,
        IReadOnlyList<Product> allProducts,
        IReadOnlyList<Store> allStores,
        decimal marketingBudget,
        ref decimal cash,
        Dictionary<(int StoreId, int ProductId), int> stock,
        DaySummaryAccumulator summary,
        int processedDay)
    {
        var stores = allStores.OrderBy(x => x.Id).ToList();
        var activeProducts = allProducts
            .Where(x => x.MinStage <= (int)game.Stage)
            .OrderBy(x => x.Id)
            .ToList();
        var automationEnabledAtStart = game.AutomationEnabled;

        if (marketingBudget > 0m)
        {
            _db.Operations.Add(new Operation
            {
                GameDay = processedDay,
                Type = OperationType.Marketing,
                Source = OperationSource.System,
                Quantity = 0,
                CashDelta = -marketingBudget,
                StockDelta = 0
            });
            cash -= marketingBudget;
        }

        var autoOrdersPlaced = 0;
        var autoOrdersSkipped = 0;
        var autoOrderMessages = new List<string>();

        if (automationEnabledAtStart)
        {
            foreach (var store in stores)
            {
                foreach (var product in activeProducts)
                {
                    var expectedRaw = DemandCalculator.ExpectedDemand(
                        product,
                        GameRules.GetWeight(game, product.Category),
                        marketingBudget,
                        game.Stage);
                    var thresholdUnits = DemandCalculator.ThresholdUnits(expectedRaw, game.ThresholdDays);
                    var targetUnits = DemandCalculator.TargetUnits(expectedRaw, game.TargetStockDays);
                    var key = (store.Id, product.Id);
                    var stockNow = stock.GetValueOrDefault(key);

                    if (stockNow > thresholdUnits)
                    {
                        continue;
                    }

                    var orderQuantity = targetUnits - stockNow;
                    if (orderQuantity <= 0)
                    {
                        continue;
                    }

                    var cost = GameRules.RoundMoney(orderQuantity * product.PurchasePrice);
                    if (cash < cost)
                    {
                        autoOrdersSkipped++;
                        autoOrderMessages.Add(
                            $"День {processedDay}: {store.Name}, {product.Name} — нужно {FormatMoney(cost)}, доступно {FormatMoney(cash)}.");
                        continue;
                    }

                    _db.Operations.Add(new Operation
                    {
                        GameDay = processedDay,
                        Type = OperationType.Purchase,
                        Source = OperationSource.Automation,
                        StoreId = store.Id,
                        ProductId = product.Id,
                        Quantity = orderQuantity,
                        UnitPrice = product.PurchasePrice,
                        CashDelta = -cost,
                        StockDelta = orderQuantity
                    });
                    cash -= cost;
                    stock[key] = stockNow + orderQuantity;
                    autoOrdersPlaced++;
                }
            }

            game.LastAutoRunDay = processedDay;
            game.LastAutoRunPlaced = autoOrdersPlaced;
            game.LastAutoRunSkipped = autoOrdersSkipped;
            game.LastAutoRunMessage = autoOrderMessages.Count == 0
                ? null
                : string.Join(" ", autoOrderMessages);
        }

        var stockBeforeSales = new Dictionary<(int StoreId, int ProductId), int>();
        var stockAfterSales = new Dictionary<(int StoreId, int ProductId), int>();
        var soldByCategory = GameRules.CategoryOrder.ToDictionary(category => category, _ => 0);
        var servedCustomers = 0;
        var lostCustomers = 0;
        var anyEligibleStock = false;
        var anyEmptyShelf = false;

        foreach (var store in stores)
        {
            foreach (var product in activeProducts)
            {
                var key = (store.Id, product.Id);
                var before = stock.GetValueOrDefault(key);
                stockBeforeSales[key] = before;

                var expectedRaw = DemandCalculator.ExpectedDemand(
                    product,
                    GameRules.GetWeight(game, product.Category),
                    marketingBudget,
                    game.Stage);
                var demand = DemandCalculator.DemandUnits(expectedRaw);
                var sold = Math.Min(demand, before);
                var lost = demand - sold;
                var revenue = GameRules.RoundMoney(sold * product.CurrentPrice);

                if (sold > 0)
                {
                    _db.Operations.Add(new Operation
                    {
                        GameDay = processedDay,
                        Type = OperationType.Sale,
                        Source = OperationSource.System,
                        StoreId = store.Id,
                        ProductId = product.Id,
                        Quantity = sold,
                        UnitPrice = product.CurrentPrice,
                        CashDelta = revenue,
                        StockDelta = -sold
                    });
                    cash += revenue;
                    stock[key] = before - sold;
                }
                else
                {
                    stock[key] = before;
                }

                var after = before - sold;
                stockAfterSales[key] = after;
                if (before > 0)
                {
                    anyEligibleStock = true;
                }

                if (before > 0 && after == 0)
                {
                    anyEmptyShelf = true;
                }

                servedCustomers += sold;
                lostCustomers += lost;
                soldByCategory[product.Category] += sold;
                summary.AddLine(
                    store.Id,
                    store.Name,
                    product.Id,
                    product.Name,
                    demand,
                    sold,
                    lost,
                    revenue);
            }
        }

        var rent = GameRules.GetStageInfo(game.Stage).RentPerDay;
        _db.Operations.Add(new Operation
        {
            GameDay = processedDay,
            Type = OperationType.Rent,
            Source = OperationSource.System,
            Quantity = 0,
            CashDelta = -rent,
            StockDelta = 0
        });
        cash -= rent;

        AdaptationEngine.UpdateWeights(game, activeProducts, soldByCategory, processedDay);
        AdaptationEngine.UpdateElasticity(
            activeProducts,
            stores,
            stockBeforeSales,
            stockAfterSales,
            processedDay);
        AdaptationEngine.UpdateThreshold(
            game,
            automationEnabledAtStart,
            anyEligibleStock,
            anyEmptyShelf,
            processedDay);

        summary.ServedCustomers += servedCustomers;
        summary.LostCustomers += lostCustomers;
        summary.AutoOrdersPlaced += autoOrdersPlaced;
        summary.AutoOrdersSkipped += autoOrdersSkipped;
        if (game.LastAutoRunDay == processedDay && game.LastAutoRunMessage is not null)
        {
            summary.AutoOrderMessage = game.LastAutoRunMessage;
        }
    }

    private static string FormatMoney(decimal value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " ₽";
    }

    private sealed class DaySummaryAccumulator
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

        private Dictionary<(int StoreId, int ProductId), DaySummaryLine> Lines { get; } = new();

        public void AddLine(
            int storeId,
            string storeName,
            int productId,
            string productName,
            int demandUnits,
            int soldUnits,
            int lostUnits,
            decimal revenue)
        {
            var key = (storeId, productId);
            if (!Lines.TryGetValue(key, out var line))
            {
                line = new DaySummaryLine
                {
                    StoreId = storeId,
                    StoreName = storeName,
                    ProductId = productId,
                    ProductName = productName
                };
                Lines[key] = line;
            }

            line.DemandUnits += demandUnits;
            line.SoldUnits += soldUnits;
            line.LostUnits += lostUnits;
            line.Revenue += revenue;
        }

        public DaySummaryDto ToSummary()
        {
            return new DaySummaryDto
            {
                DaysRequested = DaysRequested,
                DaysProcessed = DaysProcessed,
                FromDay = FromDay,
                ToDay = ToDay,
                Stopped = Stopped,
                StopMessage = StopMessage,
                ServedCustomers = ServedCustomers,
                LostCustomers = LostCustomers,
                AutoOrdersPlaced = AutoOrdersPlaced,
                AutoOrdersSkipped = AutoOrdersSkipped,
                AutoOrderMessage = AutoOrderMessage,
                Lines = Lines
                    .OrderBy(pair => pair.Key.StoreId)
                    .ThenBy(pair => pair.Key.ProductId)
                    .Select(pair => new DaySummaryLineDto
                    {
                        StoreId = pair.Value.StoreId,
                        StoreName = pair.Value.StoreName,
                        ProductId = pair.Value.ProductId,
                        ProductName = pair.Value.ProductName,
                        DemandUnits = pair.Value.DemandUnits,
                        SoldUnits = pair.Value.SoldUnits,
                        LostUnits = pair.Value.LostUnits,
                        Revenue = pair.Value.Revenue
                    })
                    .ToList()
            };
        }
    }

    private sealed class DaySummaryLine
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
}
