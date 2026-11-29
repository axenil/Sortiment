using Sortiment.Testing;

namespace Sortiment.Storage.PostgreSql.Tests;

/// <summary>
/// The PostgreSQL store follows the same catalog rules as the in-memory catalog (ADR 0020).
/// </summary>
public sealed class StoreCatalogContractTests(PostgreSqlServer postgres) : ProductCatalogContractTests<SortimentStore>
{
    private TestDatabase? _database;

    public override async ValueTask DisposeAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    protected override async ValueTask<SortimentStore> CreateCatalogAsync(TShirtCatalog definitions)
    {
        var token = TestContext.Current.CancellationToken;
        _database = await TestDatabase.CreateAsync(postgres, token);
        await StoredCatalog.SaveAsync(_database.NewStore(), definitions, token);
        return _database.NewStore();
    }
}
