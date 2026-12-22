using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StallToChain.Api;
using StallToChain.Data;
using StallToChain.Data.Entities;
using StallToChain.Domain;
using StallToChain.Tests.TestInfrastructure;
using Xunit;

namespace StallToChain.Tests;

public sealed class GameServiceTests
{
    [Fact]
    public async Task BaseDay_MatchesPnlAndBalances()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        var response = await RunBaseDayAsync(service);
        var state = response.State;

        Assert.Equal(2, state.Game.Day);
        Assert.Equal("stall", state.Game.Stage.Code);
        Assert.Equal(10330.00m, state.Metrics.Cash);
        Assert.Equal(1220.00m, state.Metrics.Revenue);
        Assert.Equal(740.00m, state.Metrics.Purchases);
        Assert.Equal(150.00m, state.Metrics.Rent);
        Assert.Equal(0.00m, state.Metrics.Marketing);
        Assert.Equal(330.00m, state.Metrics.Profit);
        Assert.Equal(0.00m, state.Metrics.Withdrawn);
        Assert.Equal(330.00m, state.Metrics.Available);
        Assert.Equal(24, response.Summary.ServedCustomers);
        Assert.Equal(0, response.Summary.LostCustomers);
        Assert.Equal(8, await db.Operations.CountAsync());
        Assert.All(state.Products, product =>
            Assert.Equal(0, product.StockByStore.Single().Quantity));
        Assert.All(state.Adaptation.CategoryWeights, weight => Assert.Equal(1.00m, weight.Weight));
        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
        Assert.All(state.Products, product => Assert.Equal(1.20m, product.Elasticity));
        Assert.All(state.Products, product => Assert.Null(product.LastElasticitySignal));
    }

    [Fact]
    public async Task NoStockDay_LosesDemandAndChargesRent()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await RunBaseDayAsync(service);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(3, state.Game.Day);
        Assert.Equal(10180.00m, state.Metrics.Cash);
        Assert.Equal(1220.00m, state.Metrics.Revenue);
        Assert.Equal(740.00m, state.Metrics.Purchases);
        Assert.Equal(300.00m, state.Metrics.Rent);
        Assert.Equal(180.00m, state.Metrics.Profit);
        Assert.Equal(180.00m, state.Metrics.Available);
        Assert.Equal(0, response.Summary.ServedCustomers);
        Assert.Equal(24, response.Summary.LostCustomers);
        Assert.Equal(3, await db.Operations.CountAsync(x => x.Type == OperationType.Sale));

        var report = await service.GetReportAsync(2);
        Assert.Equal("День 2", report.Label);
        Assert.Equal(0.00m, report.Revenue);
        Assert.Equal(0.00m, report.Purchases);
        Assert.Equal(150.00m, report.Rent);
        Assert.Equal(0.00m, report.Marketing);
        Assert.Equal(-150.00m, report.Profit);
        Assert.Equal(0.00m, report.Withdrawn);
    }

    [Fact]
    public async Task PriceChange_UpdatesElasticityAndWeights()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await BuyAsync(service, (1, 12), (3, 8), (5, 4));
        await service.SetPriceAsync(1, 48.00m);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(2, state.Game.Day);
        Assert.Equal(48.00m, state.Products.Single(x => x.Id == 1).CurrentPrice);
        Assert.Equal(1.22m, state.Products.Single(x => x.Id == 1).Elasticity);
        Assert.Equal(1.20m, state.Products.Single(x => x.Id == 3).Elasticity);
        Assert.Equal(1.20m, state.Products.Single(x => x.Id == 5).Elasticity);

        var weights = state.Adaptation.CategoryWeights.ToDictionary(x => x.Category, x => x.Weight);
        Assert.Equal(0.98m, weights["drinks"]);
        Assert.Equal(1.02m, weights["snacks"]);
        Assert.Equal(1.00m, weights["home"]);
        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
        Assert.Equal(3, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(1172.00m, state.Metrics.Revenue);
        Assert.Equal(282.00m, state.Metrics.Profit);
        Assert.Equal(10282.00m, state.Metrics.Cash);
        Assert.Equal(21, response.Summary.ServedCustomers);
        Assert.Equal(0, response.Summary.LostCustomers);
        Assert.NotNull(state.Adaptation.WeightsLastSignal);
    }

    [Fact]
    public async Task Elasticity_DecreasesWhenHighPriceSellsOut()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await BuyAsync(service, (1, 9));
        await service.SetPriceAsync(1, 48.00m);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(1.18m, state.Products.Single(x => x.Id == 1).Elasticity);
        Assert.Equal(0, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(432.00m, state.Metrics.Revenue);
        Assert.Equal(57.00m, state.Metrics.Profit);
        Assert.Equal(10057.00m, state.Metrics.Cash);
        Assert.Equal(9, response.Summary.ServedCustomers);
        Assert.Equal(12, response.Summary.LostCustomers);

        var weights = state.Adaptation.CategoryWeights.ToDictionary(x => x.Category, x => x.Weight);
        Assert.Equal(1.02m, weights["drinks"]);
        Assert.Equal(0.98m, weights["snacks"]);
        Assert.Equal(0.98m, weights["home"]);
    }

    [Fact]
    public async Task Withdrawal_LimitedToProfit_NotInPnl()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await RunBaseDayAsync(service);
        var afterWithdrawal = await service.WithdrawAsync(330.00m);

        Assert.Equal(10000.00m, afterWithdrawal.Metrics.Cash);
        Assert.Equal(330.00m, afterWithdrawal.Metrics.Profit);
        Assert.Equal(330.00m, afterWithdrawal.Metrics.Withdrawn);
        Assert.Equal(0.00m, afterWithdrawal.Metrics.Available);

        var error = await Assert.ThrowsAsync<GameException>(() => service.WithdrawAsync(0.01m));
        Assert.Equal("withdrawal_exceeds_available", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.Equal(0.01m, Assert.IsType<decimal>(error.Details["requested"]));
        Assert.Equal(0.00m, Assert.IsType<decimal>(error.Details["available"]));

        var state = await service.GetStateAsync();
        Assert.Equal(10000.00m, state.Metrics.Cash);
        Assert.Equal(330.00m, state.Metrics.Profit);
        Assert.Equal(330.00m, state.Metrics.Withdrawn);
        Assert.Equal(0.00m, state.Metrics.Available);

        var operation = await db.Operations.SingleAsync(x => x.Type == OperationType.Withdrawal);
        Assert.Equal(2, operation.GameDay);
        Assert.Null(operation.StoreId);
        Assert.Null(operation.ProductId);
        Assert.Equal(OperationSource.Manual, operation.Source);
        Assert.Equal(-330.00m, operation.CashDelta);
        Assert.Equal(9, await db.Operations.CountAsync());

        var report = await service.GetReportAsync(null);
        Assert.Equal(330.00m, report.Profit);
        Assert.Equal(330.00m, report.Withdrawn);
    }

    [Fact]
    public async Task Purchase_InsufficientFunds_NoChanges()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        var error = await Assert.ThrowsAsync<GameException>(() => service.PurchaseAsync(1, 1, 401));
        Assert.Equal("insufficient_funds", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.Equal(10025.00m, Assert.IsType<decimal>(error.Details["required"]));
        Assert.Equal(10000.00m, Assert.IsType<decimal>(error.Details["available"]));

        var state = await service.GetStateAsync();
        Assert.Equal(10000.00m, state.Metrics.Cash);
        Assert.Equal(0, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(1, await db.Operations.CountAsync());
    }

    [Fact]
    public async Task Marketing_ChangesDemandAndIsExpense()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await service.SetMarketingAsync(500.00m);
        var response = await BuyAndCloseAsync(service, (1, 14), (3, 9), (5, 5));
        var state = response.State;

        Assert.Equal(9905.00m, state.Metrics.Cash);
        Assert.Equal(1410.00m, state.Metrics.Revenue);
        Assert.Equal(855.00m, state.Metrics.Purchases);
        Assert.Equal(150.00m, state.Metrics.Rent);
        Assert.Equal(500.00m, state.Metrics.Marketing);
        Assert.Equal(-95.00m, state.Metrics.Profit);
        Assert.Equal(28, response.Summary.ServedCustomers);
        Assert.Equal(0, response.Summary.LostCustomers);
        Assert.All(state.Adaptation.CategoryWeights, weight => Assert.Equal(1.00m, weight.Weight));
        Assert.All(state.Products, product => Assert.Equal(1.20m, product.Elasticity));
        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
    }

    [Fact]
    public async Task MarketingUnaffordable_BlocksDay()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await service.PurchaseAsync(1, 1, 380);
        await service.SetMarketingAsync(1000.00m);

        var error = await Assert.ThrowsAsync<GameException>(() => service.CloseDayAsync());
        Assert.Equal("marketing_unaffordable", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.Equal(1000.00m, Assert.IsType<decimal>(error.Details["required"]));
        Assert.Equal(500.00m, Assert.IsType<decimal>(error.Details["available"]));

        var state = await service.GetStateAsync();
        Assert.Equal(1, state.Game.Day);
        Assert.Equal(500.00m, state.Metrics.Cash);
        Assert.Equal(1000.00m, state.Game.MarketingBudget);
        Assert.Equal(380, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(2, await db.Operations.CountAsync());
        Assert.Equal(0, await db.Operations.CountAsync(x =>
            x.Type == OperationType.Sale
            || x.Type == OperationType.Marketing
            || x.Type == OperationType.Rent));
    }

    [Fact]
    public async Task AutoOrder_PlacesOrdersAndLowersK()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await BuyAsync(service, (1, 12), (3, 8), (5, 4));
        await service.SetAutomationAsync(true, 2.00m);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(9590.00m, state.Metrics.Cash);
        Assert.Equal(1220.00m, state.Metrics.Revenue);
        Assert.Equal(1480.00m, state.Metrics.Purchases);
        Assert.Equal(150.00m, state.Metrics.Rent);
        Assert.Equal(-410.00m, state.Metrics.Profit);
        Assert.Equal(3, response.Summary.AutoOrdersPlaced);
        Assert.Equal(0, response.Summary.AutoOrdersSkipped);
        Assert.Equal(24, response.Summary.ServedCustomers);
        Assert.Equal(0.99m, state.Adaptation.ThresholdDays);
        Assert.Equal(12, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(8, state.Products.Single(x => x.Id == 3).StockByStore.Single().Quantity);
        Assert.Equal(4, state.Products.Single(x => x.Id == 5).StockByStore.Single().Quantity);
        Assert.NotNull(state.Automation.LastRun);
        Assert.Equal(1, state.Automation.LastRun!.Day);
        Assert.Equal(3, state.Automation.LastRun.OrdersPlaced);
        Assert.Equal(0, state.Automation.LastRun.OrdersSkipped);
        Assert.Null(state.Automation.LastRun.Message);
        Assert.Equal(11, await db.Operations.CountAsync());
        Assert.All(state.Adaptation.CategoryWeights, weight => Assert.Equal(1.00m, weight.Weight));
    }

    [Fact]
    public async Task AutoOrder_SkipsWhenCashShort_AndLowersK()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await service.PurchaseAsync(1, 1, 397);
        await service.SetAutomationAsync(true, 2.00m);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(405.00m, state.Metrics.Cash);
        Assert.Equal(480.00m, state.Metrics.Revenue);
        Assert.Equal(9925.00m, state.Metrics.Purchases);
        Assert.Equal(-9595.00m, state.Metrics.Profit);
        Assert.Equal(12, response.Summary.ServedCustomers);
        Assert.Equal(12, response.Summary.LostCustomers);
        Assert.Equal(0, response.Summary.AutoOrdersPlaced);
        Assert.Equal(2, response.Summary.AutoOrdersSkipped);
        Assert.NotNull(response.Summary.AutoOrderMessage);
        Assert.Equal(0.99m, state.Adaptation.ThresholdDays);
        Assert.Equal(1.20m, state.Products.Single(x => x.Id == 1).Elasticity);
        var weights = state.Adaptation.CategoryWeights.ToDictionary(x => x.Category, x => x.Weight);
        Assert.Equal(1.02m, weights["drinks"]);
        Assert.Equal(0.98m, weights["snacks"]);
        Assert.Equal(0.98m, weights["home"]);
        Assert.Equal(385, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(0, state.Products.Single(x => x.Id == 3).StockByStore.Single().Quantity);
        Assert.Equal(0, state.Products.Single(x => x.Id == 5).StockByStore.Single().Quantity);
        Assert.NotNull(state.Automation.LastRun);
        Assert.Equal(0, state.Automation.LastRun!.OrdersPlaced);
        Assert.Equal(2, state.Automation.LastRun.OrdersSkipped);
        Assert.NotNull(state.Automation.LastRun.Message);
    }

    [Fact]
    public async Task EmptyShelf_IncreasesK()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        var game = await db.GameStates.SingleAsync();
        game.ThresholdDays = 0.90m;
        await db.SaveChangesAsync();

        await service.SetPriceAsync(1, 32.00m);
        await BuyAsync(service, (1, 15), (3, 100), (5, 100));
        await service.SetAutomationAsync(true, 2.00m);
        var response = await service.CloseDayAsync();
        var state = response.State;

        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
        Assert.Equal(4195.00m, state.Metrics.Cash);
        Assert.Equal(-5805.00m, state.Metrics.Profit);
        Assert.Equal(27, response.Summary.ServedCustomers);
        Assert.Equal(0, response.Summary.LostCustomers);
        Assert.Equal(0, response.Summary.AutoOrdersPlaced);
        Assert.Equal(0, response.Summary.AutoOrdersSkipped);
        Assert.Equal(0, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(92, state.Products.Single(x => x.Id == 3).StockByStore.Single().Quantity);
        Assert.Equal(96, state.Products.Single(x => x.Id == 5).StockByStore.Single().Quantity);
        Assert.Equal(1.20m, state.Products.Single(x => x.Id == 1).Elasticity);
        var weights = state.Adaptation.CategoryWeights.ToDictionary(x => x.Category, x => x.Weight);
        Assert.Equal(1.02m, weights["drinks"]);
        Assert.Equal(0.98m, weights["snacks"]);
        Assert.Equal(1.00m, weights["home"]);
    }

    [Fact]
    public async Task Stages_UnlockProductsStoresAndResetRevenue()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        for (var day = 0; day < 7; day++)
        {
            await RunBaseDayAsync(service);
        }

        var ready = await service.GetStateAsync();
        Assert.Equal(8, ready.Game.Day);
        Assert.Equal(12310.00m, ready.Metrics.Cash);
        Assert.Equal(8540.00m, ready.Game.StageRevenue);
        Assert.NotNull(ready.Game.NextStage);
        Assert.True(ready.Game.NextStage!.Ready);

        var shop = await service.AdvanceStageAsync();
        Assert.Equal("shop", shop.Game.Stage.Code);
        Assert.Equal("Магазин", shop.Stores.Single().Name);
        Assert.Equal(8, shop.Game.Day);
        Assert.Equal(8, shop.Game.StageStartDay);
        Assert.Equal(0.00m, shop.Game.StageRevenue);
        Assert.Equal(6, shop.Products.Count);
        Assert.Equal(500.00m, shop.Game.Stage.RentPerDay);
        Assert.NotNull(shop.Game.NextStage);
        Assert.Equal("network", shop.Game.NextStage!.Code);
        Assert.False(shop.Game.NextStage.Ready);
        Assert.Equal(12310.00m, shop.Metrics.Cash);

        for (var day = 0; day < 5; day++)
        {
            await RunShopDayAsync(service);
        }

        var readyForNetwork = await service.GetStateAsync();
        Assert.Equal(13, readyForNetwork.Game.Day);
        Assert.Equal(16380.00m, readyForNetwork.Metrics.Cash);
        Assert.Equal(16950.00m, readyForNetwork.Game.StageRevenue);
        Assert.True(readyForNetwork.Game.NextStage!.Ready);

        var network = await service.AdvanceStageAsync();
        Assert.Equal("network", network.Game.Stage.Code);
        Assert.Null(network.Game.NextStage);
        Assert.Equal(13, network.Game.StageStartDay);
        Assert.Equal(0.00m, network.Game.StageRevenue);
        Assert.Equal(16380.00m, network.Metrics.Cash);
        Assert.Equal(3, network.Stores.Count);
        Assert.Equal(
            new[] { "Магазин №1", "Магазин №2", "Магазин №3" },
            network.Stores.OrderBy(x => x.Id).Select(x => x.Name).ToArray());
        Assert.Equal(1200.00m, network.Game.Stage.RentPerDay);
        Assert.Equal(6, network.Products.Count);
        Assert.All(network.Products, product => Assert.All(product.StockByStore,
            stock => Assert.Equal(0, stock.Quantity)));
    }

    [Fact]
    public async Task Generator_StopsWhenMarketingUnaffordable()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await service.SetMarketingAsync(1000.00m);
        var response = await service.GenerateDaysAsync(10);
        var state = response.State;
        var summary = response.Summary;

        Assert.Equal(10, summary.DaysRequested);
        Assert.Equal(8, summary.DaysProcessed);
        Assert.Equal(1, summary.FromDay);
        Assert.Equal(8, summary.ToDay);
        Assert.True(summary.Stopped);
        Assert.NotNull(summary.StopMessage);
        Assert.Equal(0, summary.ServedCustomers);
        // M=1000 raises daily demand to 16+10+5=31; 31 * 8 processed days = 248.
        Assert.Equal(248, summary.LostCustomers);
        Assert.Equal(0, summary.AutoOrdersPlaced);
        Assert.Equal(0, summary.AutoOrdersSkipped);
        Assert.Null(summary.AutoOrderMessage);
        Assert.Equal(9, state.Game.Day);
        Assert.Equal(800.00m, state.Metrics.Cash);
        Assert.Equal(0.00m, state.Metrics.Revenue);
        Assert.Equal(0.00m, state.Metrics.Purchases);
        Assert.Equal(1200.00m, state.Metrics.Rent);
        Assert.Equal(8000.00m, state.Metrics.Marketing);
        Assert.Equal(-9200.00m, state.Metrics.Profit);
        Assert.Equal(0.00m, state.Metrics.Available);
        Assert.Equal(17, await db.Operations.CountAsync());
        Assert.Equal(0, await db.Operations.CountAsync(x =>
            x.Type == OperationType.Sale || x.Type == OperationType.Purchase));
        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
        Assert.All(state.Adaptation.CategoryWeights, weight => Assert.Equal(1.00m, weight.Weight));
        Assert.Null(state.Automation.LastRun);
    }

    [Fact]
    public async Task Generator_DoesNotAdvanceStage()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        for (var day = 0; day < 7; day++)
        {
            await RunBaseDayAsync(service);
        }

        var ready = await service.GetStateAsync();
        Assert.True(ready.Game.NextStage!.Ready);

        var response = await service.GenerateDaysAsync(2);
        var state = response.State;
        var summary = response.Summary;

        Assert.Equal(2, summary.DaysProcessed);
        Assert.Equal(8, summary.FromDay);
        Assert.Equal(9, summary.ToDay);
        Assert.False(summary.Stopped);
        Assert.Equal(0, summary.ServedCustomers);
        Assert.Equal(48, summary.LostCustomers);
        Assert.Equal("stall", state.Game.Stage.Code);
        Assert.Equal(10, state.Game.Day);
        Assert.Equal(12010.00m, state.Metrics.Cash);
        Assert.Equal(8540.00m, state.Game.StageRevenue);
        Assert.True(state.Game.NextStage!.Ready);
    }

    [Fact]
    public async Task ResetAdaptation_ReturnsOnlyAdaptation()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GameService>();

        await BuyAsync(service, (1, 12), (3, 8), (5, 4));
        await service.SetPriceAsync(1, 48.00m);
        await service.CloseDayAsync();
        var operationsBefore = await db.Operations.CountAsync();

        var state = await service.ResetAdaptationAsync();

        Assert.Equal(2, state.Game.Day);
        Assert.Equal(48.00m, state.Products.Single(x => x.Id == 1).CurrentPrice);
        Assert.Equal(10282.00m, state.Metrics.Cash);
        Assert.Equal(3, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
        Assert.Equal(1.00m, state.Adaptation.ThresholdDays);
        Assert.All(state.Adaptation.CategoryWeights, weight => Assert.Equal(1.00m, weight.Weight));
        Assert.All(state.Products, product =>
        {
            Assert.Equal(1.20m, product.Elasticity);
            Assert.NotNull(product.LastElasticitySignal);
            Assert.Equal(2, product.LastElasticitySignal!.Day);
            Assert.Equal("Сброшено вручную", product.LastElasticitySignal.Text);
        });
        Assert.NotNull(state.Adaptation.WeightsLastSignal);
        Assert.Equal(2, state.Adaptation.WeightsLastSignal!.Day);
        Assert.Equal("Сброшено вручную", state.Adaptation.WeightsLastSignal.Text);
        Assert.NotNull(state.Adaptation.ThresholdLastSignal);
        Assert.Equal("Сброшено вручную", state.Adaptation.ThresholdLastSignal!.Text);
        Assert.Null(state.Automation.LastRun);
        Assert.Equal(operationsBefore, await db.Operations.CountAsync());

        var allProducts = await db.Products.OrderBy(x => x.Id).ToListAsync();
        Assert.All(allProducts, product => Assert.Equal(1.20m, product.Elasticity));
        Assert.All(allProducts, product =>
        {
            Assert.Equal(2, product.LastElasticityDay);
            Assert.Equal("Сброшено вручную", product.LastElasticityMessage);
        });
    }

    private static async Task BuyAsync(
        GameService service,
        params (int ProductId, int Quantity)[] lines)
    {
        foreach (var line in lines)
        {
            await service.PurchaseAsync(GameRules.StartingStoreId, line.ProductId, line.Quantity);
        }
    }

    private static async Task<DayActionResponse> BuyAndCloseAsync(
        GameService service,
        params (int ProductId, int Quantity)[] lines)
    {
        await BuyAsync(service, lines);
        return await service.CloseDayAsync();
    }

    private static Task<DayActionResponse> RunBaseDayAsync(GameService service)
    {
        return BuyAndCloseAsync(service, (1, 12), (3, 8), (5, 4));
    }

    private static Task<DayActionResponse> RunShopDayAsync(GameService service)
    {
        return BuyAndCloseAsync(service, (1, 18), (2, 12), (3, 12), (4, 9), (5, 6), (6, 3));
    }
}
