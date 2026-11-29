using Microsoft.Extensions.DependencyInjection;

namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// A migrated database of its own for one test. Each <see cref="NewStore"/> is a separate unit of work, as each HTTP
/// request of an application would be.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly List<AsyncServiceScope> _scopes = [];

    private TestDatabase(ServiceProvider services) => _services = services;

    public static async Task<TestDatabase> CreateAsync(PostgreSqlServer postgres, CancellationToken cancellationToken)
    {
        var connectionString = await postgres.CreateDatabaseAsync(cancellationToken);
        var services = new ServiceCollection()
            .AddSortimentPostgreSql(options => options.ConnectionString = connectionString)
            .BuildServiceProvider();
        await services.MigrateSortimentDatabaseAsync(cancellationToken);
        return new TestDatabase(services);
    }

    public SortimentStore NewStore()
    {
        var scope = _services.CreateAsyncScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<SortimentStore>();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes)
        {
            await scope.DisposeAsync();
        }

        await _services.DisposeAsync();
    }
}
