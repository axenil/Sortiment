# Sortiment

[![CI](https://github.com/axenil/Sortiment/actions/workflows/ci.yml/badge.svg)](https://github.com/axenil/Sortiment/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/axenil/Sortiment?include_prereleases)](https://github.com/axenil/Sortiment/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A lightweight, open-source **PIM (Product Information Management)** system and product data toolkit for .NET.

Shops and suppliers keep product data in spreadsheets, ERPs and web shops that disagree with each other: a product has a Swedish name but no English one, a color that one channel calls "Röd" and another "red", or a weight in grams in one place and kilograms in another. Sortiment gives that data one typed model. You define attributes, families and channels once. Every product is then validated against them, and you can see per channel and locale how complete each product is before it is published.

Sortiment is built inside-out as a family of NuGet packages that are useful on their own: a product model, storage, a headless HTTP API, and later an import engine, an admin UI and channel feeds.

> **Status:** early development (0.x). The product model, PostgreSQL storage and the HTTP API work and are tested. The admin UI is in development, and the import engine and feeds are planned. APIs may change between minor versions until 1.0.

## Features

- **A typed product model:** text, numbers, dates, booleans, single and multi select, measurements with units, identifiers and asset collections, each with its own validation rules.
- **Localized and channel-scoped values**, for example a name per language, or a description per sales channel.
- **Families and requirements:** a family decides which attributes a product has and which ones each channel requires.
- **Completeness per channel and locale:** which required values are missing before a product can be published.
- **Variants:** product models share values and categories with their variants, which differ by axes such as size or color.
- **Category trees**, with products in many categories across trees.
- **PostgreSQL storage** with `jsonb` values, optimistic concurrency and migrations.
- **A headless HTTP API** with API keys, ETags against lost updates, paged lists, RFC 9457 problem details with stable error codes, an OpenAPI document and an interactive reference.

## Packages

| Package | Purpose | Status |
|---|---|---|
| `Sortiment.Core` | Typed product model: attributes, families, variants, categories, localized and channel-scoped values, validation, completeness. No dependencies beyond .NET. | Released (0.x) |
| `Sortiment.Storage.PostgreSql` | Stores the catalog in PostgreSQL with EF Core | Released (0.x) |
| `Sortiment.Api` | Headless PIM backend over HTTP | Released as a runnable application |
| `Sortiment.Import.*` | Declarative import and mapping (CSV, Excel, JSON) with validation and dry-run diffs | Planned |
| `Sortiment.Admin` | Blazor admin UI | In development: sign-in and layout |
| `Sortiment.Feeds.*` | Validated channel feeds (Google Merchant, PriceRunner, …) | Planned |

## Requirements

| Dependency | Needed for |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download) | Building, testing and running from source. The released API needs only the ASP.NET Core 10 runtime. |
| [Docker](https://www.docker.com/products/docker-desktop/) | The local environment, which runs PostgreSQL in a container, and the integration tests (Testcontainers) |
| PostgreSQL 17 | The database, when you run the API without Docker. Earlier versions with `jsonb` are likely to work but are not tested. |

No other external services are needed. All NuGet dependencies are restored by `dotnet restore`.

## Quick start

With Docker running, start PostgreSQL, the API and the admin with one command. The Aspire AppHost creates the database, applies the migrations, generates the API keys and an admin password, and opens a dashboard with logs and traces:

```bash
git clone https://github.com/axenil/Sortiment.git
cd Sortiment
dotnet run --project src/Sortiment.AppHost
```

Then:

1. Open the dashboard link printed in the terminal, and copy the API key from the `api-key` parameter.
2. Open the interactive API reference at <http://localhost:5280/scalar>, enter the key as the bearer token, and send requests from the browser.
3. Or run the requests in [`src/Sortiment.Api/Sortiment.Api.http`](src/Sortiment.Api/Sortiment.Api.http) from Visual Studio, Rider or VS Code. They define a channel, attributes and a family, create a product, and show its completeness, an invalid value and a refused stale update. Set the environment variable `SORTIMENT_API_KEY` to the key first.
4. To use the admin, open the `admin` resource from the dashboard and sign in as `admin` with the password from the `admin-password` parameter.

A product sent to the API looks like this:

```json
{
  "sku": "TS-001",
  "family": "t_shirts",
  "values": [
    { "attribute": "name", "locale": "sv-SE", "value": { "text": "Basic-tröja" } },
    { "attribute": "color", "value": { "option": "red" } },
    { "attribute": "weight", "value": { "amount": 180, "unit": "g" } }
  ]
}
```

The response includes its completeness, for example 100 % in Swedish and 50 % in English until the English name is set.

## Installation

Each [release](https://github.com/axenil/Sortiment/releases) has the NuGet packages and a ready-to-run build of the API attached.

### The packages

The packages are not on nuget.org yet. Download the `.nupkg` files from a release into a folder, add it as a package source, and reference the packages:

```bash
dotnet nuget add source ./packages --name sortiment-local
dotnet add package Sortiment.Core --version 0.1.0
dotnet add package Sortiment.Storage.PostgreSql --version 0.1.0
```

`Sortiment.Core` works on its own, in memory. [`samples/Sortiment.Samples.Catalog`](samples/Sortiment.Samples.Catalog) defines a small clothing catalog, imports a supplier delivery, dry-runs a correction and writes a web shop feed with completeness per locale:

```bash
dotnet run --project samples/Sortiment.Samples.Catalog
```

### The API

Unzip `sortiment-api-<version>.zip` from a release, configure it (see below), and run it with the ASP.NET Core 10 runtime:

```bash
dotnet Sortiment.Api.dll --urls http://localhost:5280
```

## Configuration

The API reads its settings from the usual .NET sources: `appsettings.json`, user secrets in development, environment variables (with `__` in place of `:`) and command-line arguments. No secrets are stored in the repository.

| Setting | Environment variable | Meaning |
|---|---|---|
| `ConnectionStrings:sortiment` | `ConnectionStrings__sortiment` | The PostgreSQL connection string. Required; the API does not start without it. |
| `Sortiment:Api:Keys:0:Name` | `Sortiment__Api__Keys__0__Name` | A name for the first API key, used in logs. Add more keys with `1`, `2`, … |
| `Sortiment:Api:Keys:0:Hash` | `Sortiment__Api__Keys__0__Hash` | The SHA-256 hash of the key, as 64 hexadecimal digits. The key itself is never stored. |
| `Sortiment:Api:MigrateOnStartup` | `Sortiment__Api__MigrateOnStartup` | `true` to apply database migrations at startup. Off by default; deployments can apply them as a separate step. |

Clients send the key as `Authorization: Bearer <key>`. To make a key and its hash:

```bash
key=$(openssl rand -hex 32)
printf %s "$key" | sha256sum
```

The Aspire AppHost sets all of this for the local environment, so nothing needs configuring there.

## Development

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes
```

The tests include unit tests of the product model, integration tests of storage and the API against PostgreSQL in Docker, and architecture tests that enforce the package boundaries. CI runs all of them on every pull request.

A release is made by pushing a tag such as `v0.1.0`. The release workflow builds and tests the solution, packs the packages with the version from the tag, and creates a GitHub Release with the packages and the API attached.

```text
src/
  Sortiment.Core/                 the product model
  Sortiment.Storage.PostgreSql/   EF Core storage
  Sortiment.Api/                  the HTTP API
  Sortiment.Admin/                the admin UI (Blazor)
  Sortiment.AppHost/              the local environment (Aspire)
  Sortiment.ServiceDefaults/      health checks, telemetry, service discovery
samples/                          runnable examples
tests/                            unit, integration and architecture tests
docs/adr/                         architecture decision records
```

## Documentation

- [`src/Sortiment.Api`](src/Sortiment.Api): endpoints, value formats, status codes and error codes.
- [`src/Sortiment.Admin`](src/Sortiment.Admin): running the admin and configuring its accounts.
- [`src/Sortiment.Core`](src/Sortiment.Core) and [`src/Sortiment.Storage.PostgreSql`](src/Sortiment.Storage.PostgreSql): using the packages.
- [`docs/adr`](docs/adr): architecture decisions, such as identity, validation, variants, storage and the HTTP API.

## How it was built

Sortiment is developed with agent-driven development using [Claude Code](https://claude.com/claude-code). Each feature starts as an architecture decision record or a plan that is reviewed before implementation, and the agent implements, tests and opens pull requests that are reviewed before they are merged.

## License

[MIT](LICENSE)
