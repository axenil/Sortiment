# 0020. Product target and source

- **Status:** Accepted
- **Date:** 2026-11-29

## Context

ADR 0003 puts `IProductTarget` and `IProductSource` in `Sortiment.Core`, so that Import can write products and Feeds can read them without depending on Storage, and Storage can implement both without depending on Import or Feeds. It does not say what the interfaces contain.

The interfaces have to work for the import engine and feeds as they are designed, and for every implementation: the PostgreSQL storage, a third-party system such as a web shop that an import writes to directly, and in-memory fakes. Several forces shape them:

- **Domain types never look anything up** (ADR 0010). Setting a value takes a `FamilySchema`, and working with a variant takes a `VariantContext`. Whoever uses a target or source has to get those from somewhere.
- **Imports are large.** A supplier file can have tens of thousands of rows. Loading and saving one product per row is too slow for a database, and far too slow for a remote API.
- **Imports need dry runs.** The import engine must be able to show what would change, row by row, without changing anything.
- **Some failures are expected.** Two rows can claim the same SKU, a SKU can already belong to another product, and another user can change a product during an import. These are results, not exceptions (ADR 0005).
- **Feeds read whole catalogs,** filtered by what a channel publishes, and must not hold every product in memory at once.

## Decision

### Definitions are read through `ICatalogReader`

- `ICatalogReader` finds the definitions that product operations need: channels, family schemas, variant schemas, category trees and asset families, by ID and by code. It returns `null` for a definition that does not exist.
- `IProductTarget` and `IProductSource` both extend `ICatalogReader`. An import has to validate rows against schemas before it writes them, and a feed has to calculate completeness, so both need the same lookups from the same catalog.
- Callers resolve a schema once and reuse it for every product in a unit of work, as ADR 0010 and ADR 0017 already require.

### The target writes products and product models in batches

- `IProductTarget` loads and saves **products and product models only**. Imports of definitions, such as families or attribute options, get their own interface when the import engine needs them.
- A unit of work is a **batch**. The caller loads the existing products for a batch of SKUs, and the existing product models for a batch of codes, in one call. Products and models that do not exist yet are simply missing from the result.
- The caller changes the loaded objects and creates new ones with the normal domain API, then saves the batch in one call. Saving inserts new products and models and updates existing ones, by ID. **A batch is saved completely or not at all.**
- The target does not delete. Removing products is not part of importing, and gets its own operation if it is ever needed.
- **A dry run is a batch that is never saved.** Domain objects are changed in place, so the import engine records the state of each loaded product before it changes it, and compares the two to build the diff.

### Expected failures are results

- Saving returns a `Result` with every problem in the batch:
  - `product_target.sku_taken`: a new product, or a product whose SKU changed, has a SKU that another product already has. SKUs compare without regard to casing (ADR 0010).
  - `product_target.model_code_taken`: the same for product model codes.
  - `product_target.conflict`: a product or model changed in the target after it was loaded. Targets that can detect this must report it rather than overwrite the other change. Core's domain types carry no version; a target keeps track of the versions it loaded itself.
- When saving fails, nothing in the batch is saved.
- Infrastructure failures, such as an unreachable database, are exceptions.
- Every method is async and takes a `CancellationToken` (ADR 0003).

### The source streams products

- `IProductSource` returns products as an `IAsyncEnumerable<Product>`, so a feed can publish a whole catalog without holding it in memory. Paging, batching and ordering are left to the implementation.
- A query narrows the stream by family, category and enabled state. Completeness is not part of the query: the caller calculates it with Core, as it does everywhere else. A source may keep completeness for faster filtering later, but it has to match what Core calculates.
- Variants come with their product model's ID. The caller finds the model with `FindProductModelAsync` and the variant schema through the reader, and builds the `VariantContext` once for all variants of the model.

### An in-memory catalog in Core

- `Sortiment.Core` includes `InMemoryCatalog`, which implements `IProductTarget` and `IProductSource`, and is filled with the definitions it should serve.
- It is for tests, samples and trying out the packages, not for production. It keeps everything in memory and does not detect conflicts. It performs no I/O, so Core stays pure (principle 2).
- It follows the same rules as any target: a failed batch saves nothing, and taken SKUs and codes are reported.

## Consequences

- Import and Feeds can be built and tested against `InMemoryCatalog` before Storage exists, and can write to any system that implements the target.
- Implementing a target or source takes more than storing products: an implementation also serves the definitions those products need.
- The import engine reads and writes once per batch rather than once per row, which keeps large imports fast with a database and practical with a remote API.
- Dry runs need no support from the target, at the cost of the import engine recording the state before each change itself.
- A target that cannot save a batch atomically, such as a remote API without transactions, cannot implement the interface fully. Such targets have to document what happens after a failure part-way through.
- Imports cannot delete products. That is deliberate for now and can be added without changing the existing members.
