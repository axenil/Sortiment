namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// A test against a migrated database of its own.
/// </summary>
public abstract class StorageTest(PostgreSqlServer postgres) : IAsyncLifetime
{
    private TestDatabase? _database;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync(postgres, Token);

    public async ValueTask DisposeAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Creates a store for a new unit of work.
    /// </summary>
    protected SortimentStore NewStore() => _database!.NewStore();
}
