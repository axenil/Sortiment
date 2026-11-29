# 0021. PostgreSQL storage

- **Status:** Accepted
- **Date:** 2026-11-29

## Context

`Sortiment.Storage.PostgreSql` is the first package that stores a catalog. The API and the admin UI are built on it, and it implements `IProductTarget` and `IProductSource` (ADR 0020) for Sortiment's own catalog.

Several earlier decisions constrain it:

- **Core is pure** (ADR 0003). Domain types have no persistence constructors, no EF Core attributes and no setters. They are rebuilt with `Restore` from their public state (ADR 0011).
- **Values are flexible.** A product has any number of values, each for an attribute and a scope, and each of one of ten types (ADR 0006). The attributes a product has depend on its family.
- **Uniqueness rules are spread across several ADRs:**
  - SKUs are unique without regard to casing (ADR 0010).
  - Definition codes are unique per kind (ADR 0002).
  - Category codes are unique across all trees (ADR 0016).
  - Asset codes are unique within their asset family (ADR 0008).

  Core cannot enforce any of these, because it never sees the whole catalog.
- **Concurrent changes must be detected** rather than overwritten (`product_target.conflict`, ADR 0020), but Core's types carry no version.
- **The admin UI manages definitions,** such as families and attributes, one at a time. ADR 0020 deliberately leaves definitions out of `IProductTarget`.

## Decision

### A persistence model of its own

- EF Core with the Npgsql provider maps **internal row classes**, such as `ProductRow`, not Core's types. Mappers turn rows into domain objects with `Restore`, and domain objects into rows from their public properties.
- EF Core never tracks domain objects, uses no lazy loading, and needs nothing from Core but its public API. Round-trip tests (ADR 0011) already prove that the public state is enough.
- Tables live in a `sortiment` schema with snake_case names, so the catalog can share a database with an application.

### Tables

- **Definitions** are rows with their ID, their code and their scalar properties:
  - Labels are stored as `jsonb` (locale to text).
  - Settings that depend on the attribute type, such as a maximum length or a measurement family, are stored as `jsonb`.
  - Ordered lists of IDs, such as a channel's locales or a family variant's axes, are stored as PostgreSQL arrays.
- **Attribute options** have their own table, with the attribute, the code, the position and the labels. Values refer to options by ID, and imports find them by code.
- **A family's attributes** and **its requirements per channel** are join tables, with the attributes in order.
- **Categories** are rows with their tree, their parent and their position among their siblings.
- **Products and product models** are rows with their scalar properties and their **values in one `jsonb` column**:
  - Each value is stored as its attribute ID, its locale and channel, a type discriminator, and the typed value.
  - The JSON format belongs to the storage package. Changing it takes a migration.
- **Categories of products and product models** are join tables, so the source can filter on them in SQL.

### Uniqueness is enforced by the database

- A unique index enforces each rule above, so two concurrent writers cannot both succeed.
- **SKUs** are stored as entered, together with a normalized key (the SKU in invariant upper case), which matches how `Sku` compares. The unique index is on the key.
- **Category codes** have one unique index across all trees.
- **Asset codes** are unique per asset family.
- **Foreign keys protect references between aggregates:** a product's family, a variant's model, an option's attribute. Deleting a definition that is still in use fails with a result instead of leaving data behind.
- **Values refer to attributes inside `jsonb`, without foreign keys.** Values of attributes that leave a family stay until the application service removes them, as ADR 0010 says.
- A unique violation from the database is reported as the matching expected error, such as `product_target.sku_taken`, never as an exception.

### Concurrency through row versions

- Every aggregate row uses PostgreSQL's `xmin` system column as its version.
- A store remembers the version of every aggregate it loaded. When it saves, a row whose version changed in the meantime fails the save with `product_target.conflict`, or the matching definition error. Nothing is overwritten.
- Core's types stay without a version, as ADR 0020 requires.

### One store per unit of work

- **A store instance is one unit of work,** like an EF Core `DbContext`, and is registered as scoped. Loading and saving through the same instance is what lets it detect conflicts.
- **Every save is one transaction.** A product batch is saved completely or not at all, as ADR 0020 requires.
- The public entry point implements `IProductTarget` and `IProductSource`. It also saves and deletes definitions, one aggregate at a time, returning results with taken codes, conflicts and definitions that are still in use.
- The source streams products from one query, filtered in SQL by family, enabled state and category. A variant matches the categories of its model too. Completeness is not stored yet. It is calculated with Core, and storing it for search is decided when search needs it (ADR 0010).

### Configuration and migrations

- The package is registered with an `AddSortimentPostgreSql` extension method, configured through the options pattern (principle 14). The connection string comes from configuration or user secrets, never from code.
- EF Core migrations ship in the package. The host applies them explicitly, through a migration method or the `dotnet ef` tool, never automatically on first use.
- Migrations that have been committed are not edited (CLAUDE.md). Before the first release, they may be reset with approval.

### Tests

- Integration tests run against a real PostgreSQL in a container (Testcontainers). They need Docker, which the CI runners have.
- The ADR 0020 contract tests move to a shared test project, so the in-memory catalog and the PostgreSQL store pass the same tests.

## Consequences

- Core stays free of persistence concerns, at the cost of hand-written mappers for every aggregate. The round-trip tests and the contract tests keep the mappers honest.
- Uniqueness and conflicts are correct under concurrency, because the database enforces them, not code that reads first and writes later.
- Storing values as `jsonb` keeps adding attributes free of schema changes, and a product loads in one row. Queries on individual values, such as "every product whose color is red", need `jsonb` operators or indexes, which are added when the API or feeds need them.
- Deleting a definition that is in use fails instead of cascading. Callers clean up first, which matches how families and products already work.
- Running the integration tests locally requires Docker.
