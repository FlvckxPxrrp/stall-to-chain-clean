using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StallToChain.Domain;

namespace StallToChain.Api;

public static class GameApi
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapGameApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        api.MapGet("/state", async (GameService service, CancellationToken cancellationToken) =>
            Json(await service.GetStateAsync(cancellationToken)));

        api.MapGet("/report", async (HttpRequest request, GameService service, CancellationToken cancellationToken) =>
        {
            var day = ReadOptionalInt(request, "day");
            return Json(await service.GetReportAsync(day, cancellationToken));
        });

        api.MapGet("/operations", async (HttpRequest request, GameService service, CancellationToken cancellationToken) =>
        {
            var query = ReadOperationQuery(request);
            return Json(await service.GetOperationsPageAsync(query, cancellationToken));
        });

        api.MapPost("/purchases", async (
            PurchaseRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var storeId = RequireValue(body.StoreId, "storeId");
            var productId = RequireValue(body.ProductId, "productId");
            var quantity = RequireValue(body.Quantity, "quantity");
            var state = await service.PurchaseAsync(storeId, productId, quantity, cancellationToken);
            return Json(new { state });
        });

        api.MapPut("/products/{id:int}/price", async (
            int id,
            PriceRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var price = RequireValue(body.Price, "price");
            var state = await service.SetPriceAsync(id, price, cancellationToken);
            return Json(new { state });
        });

        api.MapPut("/settings/marketing", async (
            MarketingRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var amount = RequireValue(body.Amount, "amount");
            var state = await service.SetMarketingAsync(amount, cancellationToken);
            return Json(new { state });
        });

        api.MapPut("/settings/automation", async (
            AutomationRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var enabled = RequireValue(body.Enabled, "enabled");
            var targetStockDays = RequireValue(body.TargetStockDays, "targetStockDays");
            var state = await service.SetAutomationAsync(enabled, targetStockDays, cancellationToken);
            return Json(new { state });
        });

        api.MapPost("/withdrawals", async (
            WithdrawalRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var amount = RequireValue(body.Amount, "amount");
            var state = await service.WithdrawAsync(amount, cancellationToken);
            return Json(new { state });
        });

        api.MapPost("/days/close", async (GameService service, CancellationToken cancellationToken) =>
            Json(await service.CloseDayAsync(cancellationToken)));

        api.MapPost("/days/generate", async (
            GenerateRequest? request,
            GameService service,
            CancellationToken cancellationToken) =>
        {
            var body = RequireBody(request);
            var days = RequireValue(body.Days, "days");
            return Json(await service.GenerateDaysAsync(days, cancellationToken));
        });

        api.MapPost("/stage/advance", async (GameService service, CancellationToken cancellationToken) =>
            Json(await service.AdvanceStageAsync(cancellationToken)));

        api.MapPost("/adaptation/reset", async (GameService service, CancellationToken cancellationToken) =>
            Json(await service.ResetAdaptationAsync(cancellationToken)));

        return endpoints;
    }

    private static IResult Json<T>(T value)
    {
        return Results.Json(value, JsonOptions, "application/json; charset=utf-8");
    }

    private static T RequireValue<T>(T? value, string field) where T : struct
    {
        if (!value.HasValue)
        {
            throw GameException.Validation(field, $"Поле {field} обязательно.");
        }

        return value.Value;
    }

    private static T RequireBody<T>(T? value) where T : class
    {
        if (value is null)
        {
            throw new GameException(
                400,
                "validation_error",
                "Тело запроса обязательно.",
                new Dictionary<string, object?>());
        }

        return value;
    }

    private static int? ReadOptionalInt(HttpRequest request, string name)
    {
        if (!request.Query.TryGetValue(name, out var values))
        {
            return null;
        }

        var raw = values.ToString();
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw GameException.Validation(name, $"Параметр {name} должен быть целым числом.");
        }

        return value;
    }

    private static OperationQuery ReadOperationQuery(HttpRequest request)
    {
        return new OperationQuery
        {
            Page = ReadOptionalInt(request, "page") ?? 1,
            PageSize = ReadOptionalInt(request, "pageSize") ?? 25,
            Type = ReadOptionalOperationType(request.Query),
            StoreId = ReadOptionalInt(request, "storeId"),
            ProductId = ReadOptionalInt(request, "productId"),
            Day = ReadOptionalInt(request, "day"),
            Source = ReadOptionalOperationSource(request.Query),
            Q = request.Query.TryGetValue("q", out var q) ? q.ToString() : null
        };
    }

    private static OperationType? ReadOptionalOperationType(IQueryCollection query)
    {
        if (!query.TryGetValue("type", out var values))
        {
            return null;
        }

        return values.ToString() switch
        {
            "initialCapital" => OperationType.InitialCapital,
            "purchase" => OperationType.Purchase,
            "sale" => OperationType.Sale,
            "rent" => OperationType.Rent,
            "marketing" => OperationType.Marketing,
            "withdrawal" => OperationType.Withdrawal,
            _ => throw GameException.Validation("type", "Недопустимый тип операции.")
        };
    }

    private static OperationSource? ReadOptionalOperationSource(IQueryCollection query)
    {
        if (!query.TryGetValue("source", out var values))
        {
            return null;
        }

        return values.ToString() switch
        {
            "initial" => OperationSource.Initial,
            "manual" => OperationSource.Manual,
            "automation" => OperationSource.Automation,
            "system" => OperationSource.System,
            _ => throw GameException.Validation("source", "Недопустимый источник операции.")
        };
    }
}
