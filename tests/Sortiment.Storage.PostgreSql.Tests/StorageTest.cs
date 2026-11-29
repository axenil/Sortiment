using Microsoft.Extensions.DependencyInjection;

namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// A test against a migrated database of its own. Each <see cref="NewStore"/> is a separate unit of work, as each
/// HTTP request of an application would be.
/// </summary>
public abstract class StorageTest(PostgreSqlServer postgres) : IAsyncLifetime
{
    private readonly List<AsyncServiceScope> _scopes = [];
    private ServiceProvider? _services;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        _services = new ServiceCollection()
            .AddSortimentPostgreSql(options => options.ConnectionString = connectionString)
            .BuildServiceProvider();
        await _services.MigrateSortimentDatabaseAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes)
        {
            await scope.DisposeAsync();
        }

        if (_services is not null)
        {
            await _services.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    protected SortimentStore NewStore()
    {
        var scope = _services!.CreateAsyncScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<SortimentStore>();
    }
}
