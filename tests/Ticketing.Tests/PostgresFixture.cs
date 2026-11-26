using EventService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Infrastructure.Persistence;
using ReservationService.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace Ticketing.Tests;

/// <summary>A real PostgreSQL in Docker, with each service's own database built by its migrations.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public ReservationDbContext Reservations()
        => new(new DbContextOptionsBuilder<ReservationDbContext>()
            .UseNpgsql(ConnectionString("reservation_tests")).Options);

    public OrderDbContext Orders()
        => new(new DbContextOptionsBuilder<OrderDbContext>()
            .UseNpgsql(ConnectionString("order_tests")).Options);

    public EventDbContext Events()
        => new(new DbContextOptionsBuilder<EventDbContext>()
            .UseNpgsql(ConnectionString("event_tests")).Options);

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        await using var events = Events();
        await events.Database.MigrateAsync();

        await using var reservations = Reservations();
        await reservations.Database.MigrateAsync();

        await using var orders = Orders();
        await orders.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private string ConnectionString(string database)
        => new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = database,
            MaxPoolSize = 80
        }.ConnectionString;
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
