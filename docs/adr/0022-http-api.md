# 0022. HTTP API

- **Status:** Proposed
- **Date:** 2026-11-29

## Context

`Sortiment.Api` turns the stored catalog (ADR 0021) into a headless PIM backend. The admin UI uses it like any other client, so everything the admin can do, an integration can do too (principle 3). The tech stack is fixed: ASP.NET Core Minimal APIs with the built-in OpenAPI support, plain application services without a mediator (principle 5), and Aspire for the local environment.

Several things have to be decided before the first endpoint:

- **Identifiers.** Domain objects refer to each other by ID, but people, imports and feeds use codes and SKUs (ADR 0002).
- **Behavior.** The domain changes through methods such as `AddOption` or `MoveCategory`, not by replacing whole objects (principle 4).
- **Errors.** Expected failures are `Result`s with stable codes (ADR 0005), and they have to become HTTP responses.
- **Concurrency.** A store is one unit of work (ADR 0021) and lives for one request. Detecting that someone else changed a definition between two requests needs more than that.
- **Access.** A deployed API must not be open to everyone, but users and permissions are a later step.

## Decision

### Projects

- **`Sortiment.Api`** is the application: the endpoints, their contracts, and the application services. It references Core and Storage.
- **`Sortiment.ServiceDefaults`** holds the shared Aspire defaults: health checks, OpenTelemetry and service discovery.
- **`Sortiment.AppHost`** starts PostgreSQL and the API for local development. Aspire is referenced only by these and by the later admin host (CLAUDE.md).
- The application services stay internal to the API until another host needs them.

### Codes on the outside, IDs on the inside

- **URLs and requests identify everything by code or SKU,** for example `/api/v1/families/t_shirts` or `/api/v1/products/TS-001`.
- **References in request bodies are codes:** a family's attributes, a value's locale and channel, a selected option. The services resolve them to IDs through the store and the family schema.
- **Responses include each object's `id` as well as its code.** The `id` is read-only and never required in a request.
- **Product values are sent and returned by attribute code**, with the locale tag, the channel code and a typed value, for example `{ "attribute": "color", "value": { "option": "red" } }`.
- **JSON contracts are records of their own,** never Core's types, so the domain can change without breaking clients. Properties use camelCase.

### Endpoints follow the domain's operations

- **Each kind of definition and product has its own resource,** under `/api/v1/`. Creating uses `POST` on the collection, reading uses `GET`, and deleting uses `DELETE`.
- **Changes go through sub-resources named after the domain's methods,** for example:
  - `POST /families/{code}/attributes`
  - `PUT /families/{code}/requirements/{channel}`
  - `POST /attributes/{code}/options`
  - `POST /category-trees/{code}/categories/{category}/move`
  - `PUT /{resource}/{code}/labels/{locale}`

  There is no generic `PATCH` of a whole aggregate. Every rule stays in the domain, where it already is.
- **Product values are changed as a batch:** `PUT /products/{sku}/values` sets the values it lists and leaves the others alone, and `DELETE` on a value removes it. One request is one save, so a product never ends up half changed.
- **Lists are paged with a cursor,** in code or SKU order, at most 100 items per page. The product list filters like `ProductQuery` (ADR 0020) and includes each product's completeness per channel and locale, calculated with Core.
- **The version is in the URL** (`/api/v1/`). A new major version gets a new prefix; changes that add fields do not.

### Errors are problem details

- **Every failure is an RFC 9457 problem details response.** An `errors` extension lists every `ResultError` with its code, message and context, so clients can react to codes and point at the offending field.
- **The status code depends on the error code:**

  | Failure | Status |
  |---|---|
  | Malformed request: JSON that cannot be read, or a code or SKU that is not valid | 400 |
  | A code, SKU or locale in the URL that does not exist | 404 |
  | A taken code or SKU, or a definition that is still in use | 409 |
  | A change by someone else, detected by the store (`*.conflict`) | 409 |
  | A missing `If-Match` header on a change | 428 |
  | An `If-Match` version that is no longer current | 412 |
  | Any other domain rule | 422 |

- Unexpected exceptions become a 500 without details, and they are logged.

### Concurrency with ETags

- **Every response for a single definition or product carries an `ETag`** with the version it was loaded with. The store exposes that version for the objects it loaded.
- **Every change requires `If-Match` with that version.** The service loads the object, compares the version, applies the change and saves it.
  - If the version does not match, the request fails with 412 before anything is changed.
  - If someone else saves in between, the store reports a conflict, returned as 409.
- Creating needs no `If-Match`, because there is nothing to compare with yet.

### Keeping related data consistent

- Rules that span aggregates belong to the services, as ADRs 0010 and 0015 say. Examples: refusing to delete an option that products use, and moving values when a family variant changes.
- **Rules that touch many products,** such as removing the values of an attribute that left a family, are not done inside the request. Until a background job does them, `Validate` reports such values and effective values and completeness ignore them (ADR 0018).

### Access with API keys

- **Every endpoint except the health checks requires an API key** in the `Authorization: Bearer` header.
- **Keys are configured as SHA-256 hashes** in options (principle 14), from user secrets or environment variables. Each key has a name for logging, and no key is ever logged. Clients are told only whether a key is valid.
- Users, roles and permissions come with step 8. Until then, every key may do everything, and the admin UI uses a key of its own, kept on its server.

### Hosting

- **The API applies storage migrations at startup only if configured to do so,** for example in the local environment. Deployments apply them as a step of their own (ADR 0021).
- **The OpenAPI document** is served at `/openapi/v1.json`, so clients such as the admin UI can generate their contracts from it.

## Consequences

- Integrations and the admin UI never handle internal IDs. URLs are readable, and imports and feeds use the same codes as the API.
- The services resolve every code they receive, which costs a lookup per request. Family schemas are loaded once per request.
- There are more endpoints than a generic `PATCH` API would have, and each one maps to exactly one domain operation with its own validation.
- Clients must send `If-Match` with every change, so a lost update can never pass silently.
- API keys are enough for integrations and a single admin, but not for teams of editors with different rights. That waits for step 8.
- Cleaning up values after a family or family variant changes stays manual until a background job exists.
