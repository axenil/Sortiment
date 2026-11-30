# Sortiment.Storage.PostgreSql

PostgreSQL storage for a Sortiment catalog, built on EF Core and Npgsql (ADR 0021). It stores the definitions of `Sortiment.Core` (channels, attributes with their options, families, family variants, category trees and asset families) and its products and product models, and serves them through `ICatalogReader`, `IProductTarget` and `IProductSource` (ADR 0020).

## Registering

```csharp
builder.Services.AddSortimentPostgreSql(options =>
    options.ConnectionString = builder.Configuration.GetConnectionString("Sortiment")!);
```

Keep the connection string in user secrets or environment variables. `SortimentStore` is registered as scoped, as itself and as `ICatalogReader`, `IProductTarget` and `IProductSource`: one store per unit of work, such as an HTTP request.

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

Load and save through the same store, so that it can detect concurrent changes. `VersionOf` returns the version a definition, product or product model was loaded or last saved with, for example to send as an HTTP `ETag`; it changes with every save.

## Products

Products and product models are loaded and saved in batches through `IProductTarget`, and streamed through `IProductSource`:

```csharp
var batch = await store.LoadAsync([Sku.Parse("TS-001")], [], cancellationToken);
batch.Products[0].Disable();
var saved = await store.SaveAsync(batch, cancellationToken);

await foreach (var product in store.GetProductsAsync(ProductQuery.All with { EnabledOnly = true }, cancellationToken))
{
    // …
}
```

- **Values** are stored as `jsonb`, one array per product or model.
- **SKUs** are unique without regard to casing. The constraint is checked when the batch commits, so a batch can move a SKU from one product to another.
- **A batch is saved in one transaction.** It fails with `product_target.sku_taken`, `product_target.model_code_taken` or `product_target.conflict` instead of overwriting.
- **Streaming** reads in pages, in SKU order, filtered in SQL by family, enabled state and category. A variant also matches the categories of its model.
- **Lists for an HTTP API** read without loading for saving:
  - `ListProductsAsync` returns one page of a query after a SKU.
  - `ListVariantsAsync` returns a model's variants, for example to check that their axis values differ.
  - `IsOptionUsedAsync` tells whether any value selects an option, for example before the option is removed.
- **Deleting a definition that products use fails with `storage.in_use`:**
  - a family
  - a family variant
  - a category, including by deleting or saving its tree
