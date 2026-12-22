using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StallToChain.Data;

namespace StallToChain.Tests.TestInfrastructure;

public sealed class TestAppFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public TestAppFactory(string connectionString = "Data Source=:memory:")
    {
        _connection = new SqliteConnection(connectionString);
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var toRemove = services
                .Where(descriptor => IsDbContextRegistration(descriptor.ServiceType))
                .ToList();

            foreach (var descriptor in toRemove)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }

    private static bool IsDbContextRegistration(Type serviceType)
    {
        if (serviceType == typeof(AppDbContext)
            || serviceType == typeof(DbContextOptions<AppDbContext>)
            || serviceType == typeof(DbContextOptions))
        {
            return true;
        }

        return serviceType.IsGenericType
            && serviceType.GetGenericArguments().Length == 1
            && serviceType.GetGenericArguments()[0] == typeof(AppDbContext)
            && serviceType.GetGenericTypeDefinition().FullName
                == "Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration`1";
    }
}
