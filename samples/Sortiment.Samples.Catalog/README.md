# Catalog sample

A runnable tour of `Sortiment.Core`, without storage or any other package. It:

1. **Defines a small clothing catalog:**
   - a web shop channel in Swedish and English, and a print channel
   - the attributes of t-shirts, with select options and a weight measurement
   - a `t_shirts` family with requirements per channel
   - a family variant by colour and size
   - a category tree

   Everything has labels in both languages.
2. **Imports a supplier delivery** of four variants through `IProductTarget`. The supplier rows are applied with the domain API and saved as one batch.
3. **Dry-runs a correction** with one valid and one invalid row. It reports what would change and the row error, and saves nothing.
4. **Writes a web shop feed** through `IProductSource`. Each variant is combined with its product model and described in every locale of the channel with labels instead of codes, together with its completeness and the names of the missing attributes.

The catalog is an `InMemoryCatalog`, so the sample runs anywhere the .NET 10 SDK is installed.

## Running

From the repository root:

```bash
dotnet run --project samples/Sortiment.Samples.Catalog
```

The output looks like this:

```text
Import of the first delivery:
  4 created, 0 updated, 0 unchanged, saved.

Dry run of a correction:
  0 created, 1 updated, 0 unchanged, nothing saved.
  Row 2: Attribute 'color' has no option 'green'. [import.unknown_option]

Feed for Web shop:
  TS-LINEN-BLUE-M  sv-SE  Linnetröja       Blå    M   190 g  100 %
  TS-LINEN-BLUE-M  en-GB  –                Blue   M   190 g   66 %  missing: Name, Description
  …
```

The English locale is incomplete because the supplier only delivered Swedish texts. Adding English values for `name` and `description` to the product model makes every variant complete.

## Files

- `Definitions.cs` holds the channels, attributes, family, family variant and category tree.
- `SupplierImport.cs` is a minimal import: load a batch, apply rows, and save it unless it is a dry run or a row failed.
- `ChannelFeed.cs` is a minimal feed: stream enabled products and describe them per locale.
- `Program.cs` runs the steps in order.
