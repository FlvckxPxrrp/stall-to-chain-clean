using System.Text.Json;
using Microsoft.AspNetCore.Http;
using StallToChain.Domain;

namespace StallToChain.Api;

public sealed class ApiExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly IReadOnlyDictionary<string, object?> EmptyDetails = new Dictionary<string, object?>();

    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionMiddleware> _logger;

    public ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var isApi = context.Request.Path.StartsWithSegments("/api");
        if (isApi)
        {
            context.Response.Headers["Cache-Control"] = "no-store";
        }

        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (GameException exception)
        {
            // Current HTTP contract maps manual purchase insufficient funds to 400.
            var statusCode = exception.Code == "insufficient_funds"
                ? StatusCodes.Status400BadRequest
                : exception.StatusCode;
            await WriteErrorAsync(context, statusCode, exception.Code, exception.Message, exception.Details);
        }
        catch (BadHttpRequestException exception)
        {
            _logger.LogWarning(exception, "Bad request for {Path}.", context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "Некорректный JSON или тело запроса.");
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Invalid JSON for {Path}.", context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "Некорректный JSON или тело запроса.");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled exception for {Path}.", context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "internal_error",
                "Внутренняя ошибка сервера.");
        }
    }

    public static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? details = null)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = statusCode;
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.Headers["Cache-Control"] = "no-store";
        }

        await context.Response.WriteAsJsonAsync(
            new
            {
                error = new
                {
                    code,
                    message,
                    details = details ?? EmptyDetails
                }
            },
            JsonOptions,
            "application/json; charset=utf-8",
            context.RequestAborted);
    }
}
