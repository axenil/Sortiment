# 0023. Admin UI

- **Status:** Proposed
- **Date:** 2026-11-30

## Context

`Sortiment.Admin` is the Blazor admin UI of the PIM (step 4). Its first version, the MVP, lets a person manage the definitions of a catalog and browse and edit products. Import status waits for the import engine (step 2).

Some things are already fixed:

- **The admin is a client of the public API** (principle 3, ADR 0003). It references no project of this repository at compile time, so everything it can do, an integration can do too.
- **It uses an API key of its own, kept on its server** (ADR 0022). Users, roles and permissions come with step 8.
- **Every change needs `If-Match`** with the version that was read, and errors come as problem details with stable codes and the request field they are about (ADR 0022).
- **Aspire** starts the local environment, and it may be referenced by the admin host (CLAUDE.md).

Three things are open: how Blazor renders and where its code runs, which component library it uses, and how it reaches the API.

## Decision

### Render mode: interactive server

- **`Sortiment.Admin` is a Blazor Web App with global interactive server rendering.** Components run on the admin's server and update the browser over a SignalR connection.
- **The API key never reaches the browser.** The admin's server calls the API with it, so no backend for the frontend or token handling is needed.
- WebAssembly and auto rendering are not used. They would download the runtime to the browser and need the API key, or a proxy that holds it, on the client side. An admin with a handful of editors does not need the scale that WebAssembly offers.
- Static server rendering alone is not used either, because editing values in many locales and channels needs interactive forms.

### Component library: MudBlazor

- **The admin uses MudBlazor** (MIT) for its layout, forms, dialogs, data grids with server-side paging, tree views for category trees, and autocompletes for codes.
- It is chosen over the Fluent UI Blazor library because it is stable across major versions, has the widest set of the components that a PIM needs, and has a large community. Writing components on plain Bootstrap would cost more time than the MVP has.
- Components of the admin wrap MudBlazor where the admin has a concept of its own, such as a value editor or a locale and channel switcher, so pages depend on few MudBlazor types.

### Reaching the API

- **The admin has a typed API client of its own,** with contract records written by hand, under `Sortiment.Admin`. It sends the API key as a bearer token, keeps each resource's `ETag` and sends it as `If-Match`.
- No client is generated from the OpenAPI document for now. That would add a tool, and the contracts that the admin needs are few. When an integration needs the same client, it moves to a package of its own, `Sortiment.Client` (ADR 0003 allows this).
- **Tests run the admin's client against the real API** with a database of their own, as the API tests do, so the hand-written contracts cannot drift from the API without a failing test.
- In the local environment, the AppHost gives the admin a second generated API key and its address through service discovery. The API receives only the key's hash.
- **Errors are shown where they belong.** An error with a `field` is shown next to that field of the form; others are shown at the top of the form. A 412 tells the editor that someone else changed the object and offers to reload it.

### Editing products

- **The value form is built from the attribute definitions** that the API returns: one editor per attribute type, in the family's order, for each locale of the chosen channel where the attribute is localizable or scopable.
- **A variant shows its inherited values** read-only, with a link to its product model.
- **Changes are saved together** with `PUT /products/{sku}/values`, so one save is one version.
- Completeness per channel and locale is shown in the product list and on the product.

### MVP scope

The MVP has pages for:

- channels and their locales
- attributes, their settings and options
- families, their attributes and requirements per channel, and family variants
- category trees
- products: a paged list filtered by family, category and enabled state, and a product page with values, categories, SKU and enabled state
- product models and their variants

The UI text is in English. Labels of definitions are shown in a locale that the editor picks.

### Access until step 8

- **The admin requires sign-in** with accounts configured in options: a name and a password hash, from user secrets or environment variables (principle 14). Sign-in uses cookie authentication, and passwords are hashed with PBKDF2 from the BCL.
- Every signed-in account may do everything, as every API key may. Step 8 replaces the accounts with users and permissions.

### Projects and tests

- **`src/Sortiment.Admin`** is the host (Web SDK, not packable). It references `Sortiment.ServiceDefaults` and no other project.
- **`tests/Sortiment.Admin.Tests`** tests the API client against the real API, and components with bUnit (MIT).
- **An architecture test checks** that the admin references no project but `Sortiment.ServiceDefaults`.

## Consequences

- The admin can be deployed next to the API without exposing the API key, and integrations can do everything the admin does.
- Interactive server rendering needs a lasting connection per open tab, and a lost connection interrupts the editor until it reconnects. For a few editors this is acceptable.
- The contracts exist twice, in the API and in the admin, until a `Sortiment.Client` package exists. Tests against the real API catch the differences.
- The admin depends on MudBlazor and its look. Wrapping it in the admin's own components keeps a later change of library to those components.
- The configured accounts are enough for a demo and a small team, but not for permissions or auditing. That waits for step 8.
- Two new packages need approval before the implementation: MudBlazor and bUnit.
