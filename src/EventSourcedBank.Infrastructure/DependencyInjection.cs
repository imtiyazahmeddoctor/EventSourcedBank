using EventSourcedBank.Application.Common.Abstractions;
using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Infrastructure.EventStore;
using EventSourcedBank.Infrastructure.Projections;
using EventSourcedBank.Infrastructure.ReadModels;
using EventStore.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventSourcedBank.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // EventStoreDB client (gRPC)
        var esdbConnectionString = config.GetConnectionString("EventStore")
            ?? "esdb://localhost:2113?tls=false";
        var settings = EventStoreClientSettings.Create(esdbConnectionString);
        services.AddSingleton(new EventStoreClient(settings));
        services.AddSingleton<EventSerializer>();
        services.AddScoped<IAccountRepository, EventStoreAccountRepository>();

        // Postgres read models via EF Core
        var pgConnectionString = config.GetConnectionString("ReadDb")
            ?? "Host=localhost;Port=5432;Database=bank_read;Username=postgres;Password=postgres";
        services.AddDbContext<ReadDbContext>(opts => opts.UseNpgsql(pgConnectionString));
        services.AddScoped<IAccountReadStore, AccountReadStore>();

        // Projector as hosted service
        services.AddHostedService<AccountProjector>();

        return services;
    }
}
