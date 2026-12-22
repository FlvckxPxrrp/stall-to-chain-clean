using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StallToChain.Data;
using StallToChain.Data.Entities;
using StallToChain.Domain;
using Xunit;

namespace StallToChain.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task StateSurvivesRestartOnFileDatabase()
    {
        var databasePath = Path.Combine(
            Path.GetTempPath(),
            $"stall-to-chain-{Guid.NewGuid():N}.db");

        try
        {
            await using (var provider = CreateProvider(databasePath))
            {
                using var scope = provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await DbInitializer.InitializeAsync(db);
                var service = scope.ServiceProvider.GetRequiredService<GameService>();

                await service.SetPriceAsync(1, 48.00m);
                await service.PurchaseAsync(1, 1, 12);
                var response = await service.CloseDayAsync();

                Assert.Equal(2, response.State.Game.Day);
                Assert.Equal(9982.00m, response.State.Metrics.Cash);
                Assert.Equal(-18.00m, response.State.Metrics.Profit);
                Assert.Equal(3, response.State.Products.Single(x => x.Id == 1).StockByStore.Single().Quantity);
                Assert.Equal(48.00m, response.State.Products.Single(x => x.Id == 1).CurrentPrice);
                Assert.Equal(1.22m, response.State.Products.Single(x => x.Id == 1).Elasticity);
            }

            await using (var provider = CreateProvider(databasePath))
            {
                using var scope = provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await DbInitializer.InitializeAsync(db);
                var service = scope.ServiceProvider.GetRequiredService<GameService>();
                var state = await service.GetStateAsync();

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

                Assert.Equal(4, await db.Operations.CountAsync());
                Assert.Equal(1, await db.Operations.CountAsync(x => x.Type == OperationType.InitialCapital));
                Assert.Equal(6, await db.Products.CountAsync());
                Assert.Equal(1, await db.Stores.CountAsync());
                Assert.Equal(1, await db.GameStates.CountAsync());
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

    private static ServiceProvider CreateProvider(string databasePath)
    {
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath};Pooling=False"));
        services.AddScoped<Ledger>();
        services.AddScoped<GameService>();
        return services.BuildServiceProvider();
    }
}
