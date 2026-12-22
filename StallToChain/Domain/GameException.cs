using System.Globalization;

namespace StallToChain.Domain;

public sealed class GameException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }
    public IReadOnlyDictionary<string, object?> Details { get; }

    public GameException(
        int statusCode,
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? details = null) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Details = details ?? new Dictionary<string, object?>();
    }

    public static GameException Validation(
        string field,
        string message,
        IReadOnlyDictionary<string, object?>? extraDetails = null)
    {
        var details = extraDetails is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(extraDetails);
        details["field"] = field;
        return new GameException(400, "validation_error", message, details);
    }

    public static GameException NotFound(string entity, int id, string message)
    {
        return new GameException(404, "not_found", message, new Dictionary<string, object?>
        {
            ["entity"] = entity,
            ["id"] = id
        });
    }

    public static GameException InsufficientFunds(decimal required, decimal available)
    {
        return new GameException(
            409,
            "insufficient_funds",
            $"Недостаточно денег для закупки: нужно {Money(required)}, доступно {Money(available)}.",
            new Dictionary<string, object?>
            {
                ["required"] = required,
                ["available"] = available
            });
    }

    public static GameException MarketingUnaffordable(decimal required, decimal available)
    {
        return new GameException(
            409,
            "marketing_unaffordable",
            $"Недостаточно денег на маркетинг: нужно {Money(required)}, доступно {Money(available)}.",
            new Dictionary<string, object?>
            {
                ["required"] = required,
                ["available"] = available
            });
    }

    public static GameException WithdrawalUnavailable(decimal requested, decimal available)
    {
        return new GameException(
            409,
            "withdrawal_exceeds_available",
            $"Недостаточно доступной прибыли для вывода: запрошено {Money(requested)}, доступно {Money(available)}.",
            new Dictionary<string, object?>
            {
                ["requested"] = requested,
                ["available"] = available
            });
    }

    public static GameException ProductUnavailable(int productId)
    {
        return new GameException(
            409,
            "product_unavailable",
            $"Товар {productId} недоступен на текущем этапе.",
            new Dictionary<string, object?>
            {
                ["productId"] = productId
            });
    }

    public static GameException StageUnavailable(
        string message,
        IReadOnlyDictionary<string, object?>? details = null)
    {
        return new GameException(409, "stage_not_available", message, details);
    }

    private static string Money(decimal value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " ₽";
    }
}
