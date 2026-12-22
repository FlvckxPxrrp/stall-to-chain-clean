using Microsoft.Extensions.DependencyInjection;

namespace StallToChain.Tests.TestInfrastructure;

public sealed class TestApp : IDisposable
{
    private readonly TestAppFactory _factory;

    public TestApp(string connectionString = "Data Source=:memory:")
    {
        _factory = new TestAppFactory(connectionString);
        Client = _factory.CreateClient();
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _factory.Services;

    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
    }
}
