using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.EventStoreDb;
using Testcontainers.PostgreSql;
using Xunit;

namespace EventSourcedBank.Integration.Tests;

/// <summary>
/// Shared fixture: starts ESDB + Postgres containers once, runs the API in-memory
/// pointed at them, and tears down after all tests in the collection finish.
/// This is the most valuable kind of integration test - real dependencies, no mocks.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    private readonly EventStoreDbContainer _eventStore = new EventStoreDbBuilder()
        .WithImage("eventstore/eventstore:23.10.0-bookworm-slim")
        .Build();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("bank_read")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_eventStore.StartAsync(), _postgres.StartAsync());

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:EventStore"] = _eventStore.GetConnectionString(),
                    ["ConnectionStrings:ReadDb"] = _postgres.GetConnectionString()
                });
            });
        });

        // Force the app to build so EnsureCreated runs before tests use the client
        _ = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Factory?.Dispose();
        await Task.WhenAll(_eventStore.DisposeAsync().AsTask(), _postgres.DisposeAsync().AsTask());
    }
}

[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFixture> { }
