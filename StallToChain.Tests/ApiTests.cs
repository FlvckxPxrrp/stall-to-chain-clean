using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using StallToChain.Api;
using StallToChain.Tests.TestInfrastructure;
using Xunit;

namespace StallToChain.Tests;

public sealed class ApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Errors_ReturnContractEnvelopes_AndDoNotChangeState()
    {
        using var app = new TestApp();
        var client = app.Client;

        var quantityError = await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new { storeId = 1, productId = 1, quantity = 0 }),
            HttpStatusCode.BadRequest,
            "validation_error");
        Assert.Equal(
            "quantity",
            quantityError.GetProperty("details").GetProperty("field").GetString());

        var productError = await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new { storeId = 1, productId = 999, quantity = 1 }),
            HttpStatusCode.NotFound,
            "not_found");
        Assert.Equal(
            "product",
            productError.GetProperty("details").GetProperty("entity").GetString());
        Assert.Equal(999, productError.GetProperty("details").GetProperty("id").GetInt32());

        var fundsError = await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new { storeId = 1, productId = 1, quantity = 401 }),
            HttpStatusCode.BadRequest,
            "insufficient_funds");
        Assert.Equal(10025.00m, fundsError.GetProperty("details").GetProperty("required").GetDecimal());
        Assert.Equal(10000.00m, fundsError.GetProperty("details").GetProperty("available").GetDecimal());

        var priceError = await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/products/1/price", new { price = 80.01m }),
            HttpStatusCode.BadRequest,
            "validation_error");
        var priceDetails = priceError.GetProperty("details");
        Assert.Equal("price", priceDetails.GetProperty("field").GetString());
        Assert.Equal(25.01m, priceDetails.GetProperty("min").GetDecimal());
        Assert.Equal(80.00m, priceDetails.GetProperty("max").GetDecimal());

        var productUnavailableError = await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/products/2/price", new { price = 60.00m }),
            HttpStatusCode.Conflict,
            "product_unavailable");
        Assert.Equal(2, productUnavailableError.GetProperty("details").GetProperty("productId").GetInt32());

        var stageError = await AssertErrorAsync(
            await client.PostAsync("/api/stage/advance", null),
            HttpStatusCode.Conflict,
            "stage_not_available");
        var stageDetails = stageError.GetProperty("details");
        Assert.Equal(8000.00m, stageDetails.GetProperty("requiredStageRevenue").GetDecimal());
        Assert.Equal(12000.00m, stageDetails.GetProperty("requiredCash").GetDecimal());
        Assert.Equal(0.00m, stageDetails.GetProperty("stageRevenue").GetDecimal());
        Assert.Equal(10000.00m, stageDetails.GetProperty("cash").GetDecimal());

        await AssertErrorAsync(
            await client.PostAsync(
                "/api/purchases",
                new StringContent("{", Encoding.UTF8, "application/json")),
            HttpStatusCode.BadRequest,
            "validation_error");

        var missingAmountError = await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/settings/marketing", new { }),
            HttpStatusCode.BadRequest,
            "validation_error");
        Assert.Equal(
            "amount",
            missingAmountError.GetProperty("details").GetProperty("field").GetString());

        var missingEnabledError = await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/settings/automation", new { targetStockDays = 2.00m }),
            HttpStatusCode.BadRequest,
            "validation_error");
        Assert.Equal(
            "enabled",
            missingEnabledError.GetProperty("details").GetProperty("field").GetString());

        var unknownRouteError = await AssertErrorAsync(
            await client.GetAsync("/api/no-such-route"),
            HttpStatusCode.NotFound,
            "not_found");
        Assert.Equal(JsonValueKind.Object, unknownRouteError.GetProperty("details").ValueKind);

        await AssertErrorAsync(
            await client.PostAsync("/api/state", null),
            HttpStatusCode.MethodNotAllowed,
            "method_not_allowed");

        var state = await GetStateAsync(client);
        Assert.Equal(10000.00m, state.Metrics.Cash);
        Assert.All(state.Products, product =>
            Assert.All(product.StockByStore, stock => Assert.Equal(0, stock.Quantity)));

        var operations = await GetOperationsAsync(client, string.Empty);
        Assert.Equal(1, operations.Total);
    }

    [Fact]
    public async Task Operations_FilterAndPaginate_AndReconcileWithState()
    {
        using var app = new TestApp();
        var client = app.Client;
        await CreateBaseDayAsync(client);

        var all = await GetOperationsAsync(client, string.Empty);
        Assert.Equal(8, all.Total);
        Assert.Equal(10330.00m, all.Totals.CashDelta);
        Assert.Equal(0, all.Totals.StockDelta);
        Assert.Equal(1, all.Page);
        Assert.Equal(25, all.PageSize);
        Assert.Equal(1, all.TotalPages);

        var sales = await GetOperationsAsync(client, "?type=sale");
        Assert.Equal(3, sales.Total);
        Assert.Equal(1220.00m, sales.Totals.CashDelta);
        Assert.Equal(-24, sales.Totals.StockDelta);

        var purchases = await GetOperationsAsync(client, "?type=purchase&page=1&pageSize=2");
        Assert.Equal(2, purchases.Items.Count);
        Assert.Equal(3, purchases.Total);
        Assert.Equal(2, purchases.TotalPages);
        Assert.Equal(-740.00m, purchases.Totals.CashDelta);
        Assert.Equal(24, purchases.Totals.StockDelta);

        var business = await GetOperationsAsync(client, "?storeId=0");
        Assert.Equal(2, business.Total);
        Assert.Equal(9850.00m, business.Totals.CashDelta);

        var search = await GetOperationsAsync(client, $"?q={Uri.EscapeDataString("вода")}");
        Assert.Equal(2, search.Total);
        Assert.Equal(180.00m, search.Totals.CashDelta);
        Assert.Equal(0, search.Totals.StockDelta);

        var empty = await GetOperationsAsync(client, "?type=marketing");
        Assert.Equal(0, empty.Total);
        Assert.Empty(empty.Items);
        Assert.Equal(1, empty.Page);
        Assert.Equal(1, empty.TotalPages);

        var lastPage = await GetOperationsAsync(client, "?page=99&pageSize=2");
        Assert.Equal(8, lastPage.Total);
        Assert.Equal(4, lastPage.TotalPages);
        Assert.Equal(4, lastPage.Page);
        Assert.Equal(2, lastPage.Items.Count);

        var state = await GetStateAsync(client);
        Assert.Equal(all.Totals.CashDelta, state.Metrics.Cash);
        Assert.Equal(
            all.Totals.StockDelta,
            state.Products.Sum(product => product.StockByStore.Sum(stock => stock.Quantity)));

        await AssertErrorAsync(
            await client.GetAsync("/api/operations?type=unknown"),
            HttpStatusCode.BadRequest,
            "validation_error");
        var pageError = await AssertErrorAsync(
            await client.GetAsync("/api/operations?page=0"),
            HttpStatusCode.BadRequest,
            "validation_error");
        Assert.Equal("page", pageError.GetProperty("details").GetProperty("field").GetString());
    }

    [Fact]
    public async Task Withdrawal_StaysOutsideProfit_AndReportsCanBeFiltered()
    {
        using var app = new TestApp();
        var client = app.Client;
        await CreateBaseDayAsync(client);

        var withdrawalResponse = await client.PostAsJsonAsync(
            "/api/withdrawals",
            new { amount = 100.00m });
        var withdrawalState = (await ReadSuccessAsync<StateEnvelope>(withdrawalResponse)).State;
        Assert.Equal(10230.00m, withdrawalState.Metrics.Cash);
        Assert.Equal(330.00m, withdrawalState.Metrics.Profit);
        Assert.Equal(100.00m, withdrawalState.Metrics.Withdrawn);
        Assert.Equal(230.00m, withdrawalState.Metrics.Available);

        var state = await GetStateAsync(client);
        Assert.Equal(10230.00m, state.Metrics.Cash);
        Assert.Equal(330.00m, state.Metrics.Profit);
        Assert.Equal(100.00m, state.Metrics.Withdrawn);
        Assert.Equal(230.00m, state.Metrics.Available);

        var allTime = await GetReportAsync(client, null);
        Assert.Null(allTime.Day);
        Assert.Equal("Всё время", allTime.Label);
        Assert.Equal(330.00m, allTime.Profit);
        Assert.Equal(100.00m, allTime.Withdrawn);

        var dayOne = await GetReportAsync(client, 1);
        Assert.Equal(1, dayOne.Day);
        Assert.Equal("День 1", dayOne.Label);
        Assert.Equal(1220.00m, dayOne.Revenue);
        Assert.Equal(740.00m, dayOne.Purchases);
        Assert.Equal(150.00m, dayOne.Rent);
        Assert.Equal(0.00m, dayOne.Marketing);
        Assert.Equal(330.00m, dayOne.Profit);
        Assert.Equal(0.00m, dayOne.Withdrawn);

        var dayTwo = await GetReportAsync(client, 2);
        Assert.Equal(2, dayTwo.Day);
        Assert.Equal("День 2", dayTwo.Label);
        Assert.Equal(0.00m, dayTwo.Revenue);
        Assert.Equal(0.00m, dayTwo.Purchases);
        Assert.Equal(0.00m, dayTwo.Rent);
        Assert.Equal(0.00m, dayTwo.Marketing);
        Assert.Equal(0.00m, dayTwo.Profit);
        Assert.Equal(100.00m, dayTwo.Withdrawn);

        await AssertErrorAsync(
            await client.GetAsync("/api/report?day=0"),
            HttpStatusCode.BadRequest,
            "validation_error");
        await AssertErrorAsync(
            await client.GetAsync("/api/report?day=3"),
            HttpStatusCode.BadRequest,
            "validation_error");
    }

    [Fact]
    public async Task AutoOrder_CanPlaceSomeOrdersAndSkipOthers_JournalStaysAuthoritative()
    {
        using var app = new TestApp();
        var client = app.Client;

        var beforeAutomation = await PurchaseAsync(client, 1, 368);
        Assert.Equal(800.00m, beforeAutomation.Metrics.Cash);

        var automationResponse = await client.PutAsJsonAsync(
            "/api/settings/automation",
            new { enabled = true, targetStockDays = 2.00m });
        var automationState = (await ReadSuccessAsync<StateEnvelope>(automationResponse)).State;
        Assert.True(automationState.Automation.Enabled);
        Assert.Equal(2.00m, automationState.Automation.TargetStockDays);

        var closeResponse = await client.PostAsync("/api/days/close", null);
        var day = await ReadSuccessAsync<DayActionResponse>(closeResponse);
        var summary = day.Summary;
        var state = day.State;

        Assert.Equal(1, summary.AutoOrdersPlaced);
        Assert.Equal(1, summary.AutoOrdersSkipped);
        Assert.NotNull(summary.AutoOrderMessage);
        Assert.Equal(20, summary.ServedCustomers);
        Assert.Equal(4, summary.LostCustomers);
        Assert.Equal(1010.00m, state.Metrics.Cash);
        Assert.Equal(9920.00m, state.Metrics.Purchases);
        Assert.Equal(1080.00m, state.Metrics.Revenue);
        Assert.Equal(150.00m, state.Metrics.Rent);
        Assert.Equal(-8990.00m, state.Metrics.Profit);
        Assert.Equal(0.99m, state.Adaptation.ThresholdDays);
        Assert.NotNull(state.Automation.LastRun);
        Assert.Equal(1, state.Automation.LastRun!.Day);
        Assert.Equal(1, state.Automation.LastRun.OrdersPlaced);
        Assert.Equal(1, state.Automation.LastRun.OrdersSkipped);
        Assert.NotNull(state.Automation.LastRun.Message);

        var automationOperations = await GetOperationsAsync(client, "?source=automation");
        Assert.Equal(1, automationOperations.Total);
        var autoOrder = Assert.Single(automationOperations.Items);
        Assert.Equal(3, autoOrder.ProductId);
        Assert.Equal(16, autoOrder.Quantity);
        Assert.Equal(-720.00m, autoOrder.CashDelta);
        Assert.Equal(16, autoOrder.StockDelta);
        Assert.Equal("automation", autoOrder.Source);
        Assert.Equal(-720.00m, automationOperations.Totals.CashDelta);
        Assert.Equal(16, automationOperations.Totals.StockDelta);

        var allOperations = await GetOperationsAsync(client, string.Empty);
        Assert.Equal(6, allOperations.Total);
        Assert.Equal(allOperations.Totals.CashDelta, state.Metrics.Cash);
        Assert.Equal(
            allOperations.Totals.StockDelta,
            state.Products.Sum(product => product.StockByStore.Sum(stock => stock.Quantity)));
    }

    [Fact]
    public async Task ApiState_SurvivesHostRestart_OnFileDatabase()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            $"stall-to-chain-api-{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={databasePath};Pooling=False";

        try
        {
            using (var app = new TestApp(connectionString))
            {
                var client = app.Client;
                var priceResponse = await client.PutAsJsonAsync(
                    "/api/products/1/price",
                    new { price = 48.00m });
                await ReadSuccessAsync<StateEnvelope>(priceResponse);
                await PurchaseAsync(client, 1, 12);

                var closeResponse = await client.PostAsync("/api/days/close", null);
                var closingState = (await ReadSuccessAsync<DayActionResponse>(closeResponse)).State;
                Assert.Equal(2, closingState.Game.Day);
                Assert.Equal(9982.00m, closingState.Metrics.Cash);
                Assert.Equal(-18.00m, closingState.Metrics.Profit);
                Assert.Equal(3, closingState.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
                Assert.Equal(48.00m, closingState.Products.Single(x => x.Id == 1).CurrentPrice);
                Assert.Equal(1.22m, closingState.Products.Single(x => x.Id == 1).Elasticity);
            }

            using (var app = new TestApp(connectionString))
            {
                var client = app.Client;
                var state = await GetStateAsync(client);
                Assert.Equal(2, state.Game.Day);
                Assert.Equal(9982.00m, state.Metrics.Cash);
                Assert.Equal(-18.00m, state.Metrics.Profit);
                Assert.Equal(3, state.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
                Assert.Equal(48.00m, state.Products.Single(x => x.Id == 1).CurrentPrice);
                Assert.Equal(1.22m, state.Products.Single(x => x.Id == 1).Elasticity);

                var weights = state.Adaptation.CategoryWeights.ToDictionary(x => x.Category, x => x.Weight);
                Assert.Equal(1.02m, weights["drinks"]);
                Assert.Equal(0.98m, weights["snacks"]);
                Assert.Equal(0.98m, weights["home"]);

                var operations = await GetOperationsAsync(client, string.Empty);
                Assert.Equal(4, operations.Total);
                Assert.Equal(1, operations.Items.Count(x => x.Type == "initialCapital"));
            }
        }
        finally
        {
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }

    private static async Task<StateDto> GetStateAsync(HttpClient client)
    {
        return await ReadSuccessAsync<StateDto>(await client.GetAsync("/api/state"));
    }

    private static async Task<ReportDto> GetReportAsync(HttpClient client, int? day)
    {
        var url = day.HasValue ? $"/api/report?day={day.Value}" : "/api/report";
        return await ReadSuccessAsync<ReportDto>(await client.GetAsync(url));
    }

    private static async Task<OperationsPageDto> GetOperationsAsync(HttpClient client, string query)
    {
        return await ReadSuccessAsync<OperationsPageDto>(
            await client.GetAsync("/api/operations" + query));
    }

    private static async Task<StateDto> PurchaseAsync(HttpClient client, int productId, int quantity)
    {
        var response = await client.PostAsJsonAsync(
            "/api/purchases",
            new { storeId = 1, productId, quantity });
        return (await ReadSuccessAsync<StateEnvelope>(response)).State;
    }

    private static async Task<DayActionResponse> CreateBaseDayAsync(HttpClient client)
    {
        await PurchaseAsync(client, 1, 12);
        await PurchaseAsync(client, 3, 8);
        await PurchaseAsync(client, 5, 4);
        var response = await client.PostAsync("/api/days/close", null);
        return await ReadSuccessAsync<DayActionResponse>(response);
    }

    private static async Task<T> ReadSuccessAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);

        var body = await response.Content.ReadAsStringAsync();
        var value = JsonSerializer.Deserialize<T>(body, JsonOptions);
        Assert.NotNull(value);
        return value!;
    }

    private static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        AssertNoStore(response);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.True(root.TryGetProperty("error", out var error));
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
        Assert.True(error.TryGetProperty("details", out var details));
        Assert.Equal(JsonValueKind.Object, details.ValueKind);
        return error.Clone();
    }

    private static void AssertNoStore(HttpResponseMessage response)
    {
        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    private sealed class StateEnvelope
    {
        public StateDto State { get; set; } = new();
    }
}
