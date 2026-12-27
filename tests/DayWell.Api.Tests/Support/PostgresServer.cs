using DayWell.Api.Tests.Support;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresServer))]

namespace DayWell.Api.Tests.Support;

/// <summary>One real PostgreSQL for the whole test run. Every test class gets a database of its own in it.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    // Nothing has to survive a crash here, so the server may skip waiting for the disk.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithCommand("-c", "fsync=off", "-c", "full_page_writes=off", "-c", "synchronous_commit=off", "-c", "max_connections=300")
        .Build();

    private int _databases;

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public string CreateDatabase()
    {
        var name = $"daywell_{Interlocked.Increment(ref _databases)}";

        using var connection = new NpgsqlConnection(_container.GetConnectionString());
        connection.Open();
        using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        command.ExecuteNonQuery();

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, MaxPoolSize = 20 }.ConnectionString;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
