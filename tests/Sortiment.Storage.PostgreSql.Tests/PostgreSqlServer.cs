using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Sortiment.Storage.PostgreSql.Tests.PostgreSqlServer))]

namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// One PostgreSQL server in a container for the whole test run. Every test gets a database of its own, so tests are
/// independent and can run in parallel.
/// </summary>
public sealed class PostgreSqlServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>
    /// Creates an empty database and returns its connection string.
    /// </summary>
    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
