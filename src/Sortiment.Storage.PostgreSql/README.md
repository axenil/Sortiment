# Sortiment.Storage.PostgreSql

PostgreSQL storage for a Sortiment catalog, built on EF Core and Npgsql (ADR 0021). It stores the definitions of `Sortiment.Core` (channels, attributes with their options, families, family variants, category trees and asset families) and serves them through `ICatalogReader`.

## Registering

```csharp
builder.Services.AddSortimentPostgreSql(options =>
    options.ConnectionString = builder.Configuration.GetConnectionString("Sortiment")!);
```

Keep the connection string in user secrets or environment variables. `SortimentStore` is registered as scoped, as itself and as `ICatalogReader`: one store per unit of work, such as an HTTP request.

The catalog lives in its own `sortiment` schema, so it can share a database with an application. Its tables are created and updated by EF Core migrations, which the host applies explicitly, for example at startup:

```csharp
await app.Services.MigrateSortimentDatabaseAsync(cancellationToken);
```

## Saving and deleting definitions

```csharp
var family = await store.FindFamilyAsync(FamilyCode.Parse("t_shirts"), cancellationToken);
family!.SetLabel(Locale.Parse("sv-SE"), "T-tröjor");
var saved = await store.SaveAsync(family, cancellationToken);
```

- `SaveAsync` inserts a definition that the store did not load and updates one that it did.
- Every save is one transaction.
- Expected failures are results:
  - `storage.code_taken` when the code is used by another definition of the same kind. Category codes are unique across all trees.
  - `storage.conflict` when someone else changed or deleted the definition after it was loaded.
  - `storage.in_use` when deleting a definition that others still use, such as an attribute that a family has.

Load and save through the same store, so that it can detect concurrent changes.
