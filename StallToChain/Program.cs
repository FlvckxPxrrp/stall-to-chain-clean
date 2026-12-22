using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using StallToChain.Api;
using StallToChain.Data;
using StallToChain.Domain;

var builder = WebApplication.CreateBuilder(args);
var databasePath = Path.Combine(builder.Environment.ContentRootPath, "stalltochain.db");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddScoped<Ledger>();
builder.Services.AddScoped<GameService>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DbInitializer.InitializeAsync(db);
}

app.UseMiddleware<ApiExceptionMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStatusCodePages(async statusCodeContext =>
{
    var context = statusCodeContext.HttpContext;
    if (context.Response.HasStarted || !context.Request.Path.StartsWithSegments("/api"))
    {
        return;
    }

    switch (context.Response.StatusCode)
    {
        case StatusCodes.Status400BadRequest:
            await ApiExceptionMiddleware.WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "Некорректный запрос.");
            break;
        case StatusCodes.Status404NotFound:
            await ApiExceptionMiddleware.WriteErrorAsync(
                context,
                StatusCodes.Status404NotFound,
                "not_found",
                "Запрос не найден.");
            break;
        case StatusCodes.Status405MethodNotAllowed:
            await ApiExceptionMiddleware.WriteErrorAsync(
                context,
                StatusCodes.Status405MethodNotAllowed,
                "method_not_allowed",
                "Метод не поддерживается для этого пути.");
            break;
        case StatusCodes.Status415UnsupportedMediaType:
            await ApiExceptionMiddleware.WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "Некорректный Content-Type или тело запроса.");
            break;
        case >= 500:
            await ApiExceptionMiddleware.WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "internal_error",
                "Внутренняя ошибка сервера.");
            break;
    }
});
app.MapGameApi();

app.Run();

public partial class Program
{
}
