# Sortiment.Api

The HTTP API of Sortiment, a headless PIM backend built with ASP.NET Core Minimal APIs (ADR 0022). It serves the catalog stored by `Sortiment.Storage.PostgreSql`. The admin UI uses it like any other client.

## Running

The easiest way is the Aspire AppHost, which starts PostgreSQL, applies the migrations and configures an API key:

```bash
dotnet run --project src/Sortiment.AppHost
```

The key is generated on the first run and kept in the AppHost's user secrets. The dashboard shows it under the `api-key` parameter.

To run the API on its own, configure it through user secrets or environment variables:

| Setting | Meaning |
|---|---|
| `ConnectionStrings:sortiment` | The PostgreSQL connection string |
| `Sortiment:Api:Keys:0:Name` | A name for the key's client, used in logs |
| `Sortiment:Api:Keys:0:Hash` | The SHA-256 hash of the key, as 64 hexadecimal digits |
| `Sortiment:Api:MigrateOnStartup` | `true` to apply the storage migrations at startup. Deployments migrate in a step of their own. |

A key's hash can be calculated like this:

```bash
printf '%s' "$KEY" | sha256sum
```

## Calling

- **Authentication:** every endpoint except `/health` and `/alive` needs a key, sent as `Authorization: Bearer <key>`.
- **OpenAPI:** the document is served at `/openapi/v1.json`, and an interactive reference at `/scalar`, where requests can be sent with an API key.
- **Example requests:** `Sortiment.Api.http` walks through defining a catalog and creating a product, for the HTTP client of Visual Studio, Rider or VS Code.
- **Codes outside, IDs inside:** URLs and requests name everything by code, for example `/api/v1/attributes/color`. Responses include each object's read-only `id` as well.
- **Versions:** a single resource is returned with an `ETag`. Every change needs `If-Match` with that ETag. A missing header is a 428, and a stale one a 412.
- **Lists** are paged by code: `?limit=` (1–100, default 50) and `?after=`, taken from the `next` of the previous page.
- **Errors** are RFC 9457 problem details. Their `errors` extension lists each error with its stable `code`, a `message`, and a `context` that names what it is about, such as the request `field`.

| Failure | Status |
|---|---|
| Malformed request, or a code or locale that is not valid | 400 |
| Missing or invalid API key | 401 |
| A code in the URL that does not exist | 404 |
| A taken code, a definition still in use, or a change by someone else | 409 |
| A stale `If-Match` | 412 |
| Any other domain rule | 422 |
| A missing `If-Match` | 428 |

## Endpoints

All endpoints are under `/api/v1`.

**Channels**

| Endpoint | Operation |
|---|---|
| `GET /channels`, `POST /channels` | List and create channels |
| `GET /channels/{code}`, `DELETE /channels/{code}` | Get and delete a channel |
| `POST /channels/{code}/locales`, `DELETE /channels/{code}/locales/{locale}` | Add and remove a locale |
| `PUT /channels/{code}/labels/{locale}`, `DELETE …` | Set and remove a label |

**Attributes**

| Endpoint | Operation |
|---|---|
| `GET /attributes`, `POST /attributes` | List and create attributes |
| `GET /attributes/{code}`, `DELETE /attributes/{code}` | Get and delete an attribute |
| `PUT /attributes/{code}/labels/{locale}`, `DELETE …` | Set and remove a label |
| `PUT /attributes/{code}/max-length` | Text, text area and identifier attributes |
| `PUT /attributes/{code}/range`, `PUT /attributes/{code}/decimal-places` | Number attributes |
| `PUT /attributes/{code}/max-count` | Asset collection attributes |
| `POST /attributes/{code}/options`, `DELETE /attributes/{code}/options/{option}` | Add and remove an option |
| `PUT /attributes/{code}/options/{option}/labels/{locale}`, `DELETE …` | Set and remove an option's label |

**Families**

| Endpoint | Operation |
|---|---|
| `GET /families`, `POST /families` | List and create families |
| `GET /families/{code}`, `DELETE /families/{code}` | Get and delete a family |
| `POST /families/{code}/attributes`, `DELETE /families/{code}/attributes/{attribute}` | Add and remove an attribute. An axis of a family variant cannot be removed. |
| `PUT /families/{code}/requirements/{channel}` | Set the attributes a channel requires |
| `PUT /families/{code}/labels/{locale}`, `DELETE …` | Set and remove a label |
| `GET /families/{code}/variants` | List the family's variants |

**Family variants**

| Endpoint | Operation |
|---|---|
| `POST /family-variants` | Create a family variant with its family, axes and variant attributes |
| `GET /family-variants/{code}`, `DELETE /family-variants/{code}` | Get and delete a family variant |
| `POST /family-variants/{code}/attributes`, `DELETE /family-variants/{code}/attributes/{attribute}` | Move an attribute to the variants or back to the model |
| `PUT /family-variants/{code}/labels/{locale}`, `DELETE …` | Set and remove a label |

Removing an attribute from a family, or moving one between the model and the variants, leaves the values that products already have. Until a background job cleans them up, validation reports them, and effective values and completeness ignore them.

**Category trees**

| Endpoint | Operation |
|---|---|
| `GET /category-trees`, `POST /category-trees` | List and create trees |
| `GET /category-trees/{code}`, `DELETE /category-trees/{code}` | Get a tree with its categories, depth first, and delete it |
| `PUT /category-trees/{code}/labels/{locale}`, `DELETE …` | Set and remove a tree's label |
| `POST /category-trees/{code}/categories` | Add a category under a parent, or at the top level |
| `DELETE /category-trees/{code}/categories/{category}` | Remove a category without subcategories or products |
| `POST /category-trees/{code}/categories/{category}/move` | Move a category, with its subcategories, to a parent and position |
| `PUT /category-trees/{code}/categories/{category}/labels/{locale}`, `DELETE …` | Set and remove a category's label |

**Products**

| Endpoint | Operation |
|---|---|
| `GET /products` | List products by SKU, with their completeness. Filter with `family`, `category` (both repeatable) and `enabledOnly`. |
| `POST /products` | Create a simple product with `family`, or a variant with `model`, optionally with values and categories |
| `GET /products/{sku}` | Get a product with its completeness |
| `PUT /products/{sku}/sku` | Change the SKU |
| `POST /products/{sku}/enable`, `POST /products/{sku}/disable` | Enable and disable a product |
| `PUT /products/{sku}/family` | Move a simple product to another family, removing values the family does not have |
| `PUT /products/{sku}/values` | Set values in one save |
| `DELETE /products/{sku}/values/{attribute}?locale=&channel=` | Remove one value |
| `POST /products/{sku}/categories`, `DELETE /products/{sku}/categories/{category}` | Add a product to a category and remove it |

**Product models**

| Endpoint | Operation |
|---|---|
| `POST /product-models` | Create a product model of a family variant, optionally with values and categories |
| `GET /product-models/{code}` | Get a product model |
| `GET /product-models/{code}/variants` | List the model's variants by SKU, with their completeness |
| `PUT /product-models/{code}/values`, `DELETE /product-models/{code}/values/{attribute}?locale=&channel=` | Set values in one save, and remove one value |
| `POST /product-models/{code}/categories`, `DELETE /product-models/{code}/categories/{category}` | Add a model to a category and remove it |

A value names its attribute by code, its scope by locale tag and channel code, and holds the field of its attribute's type:

```json
{ "attribute": "weight", "locale": null, "channel": null, "value": { "amount": 180.5, "unit": "g" } }
```

| Type | Value |
|---|---|
| Text, text area, identifier | `{ "text": "Basic tee" }` |
| Boolean | `{ "boolean": true }` |
| Number | `{ "number": 4.5 }` |
| Date | `{ "date": "2026-03-01" }` |
| Single select | `{ "option": "red" }` |
| Multi select | `{ "options": ["cotton", "linen"] }` |
| Measurement | `{ "amount": 180.5, "unit": "g" }` |

Asset collection values are returned with asset IDs, and setting them fails with `request.value_not_supported`.

A variant shows its own values and categories, and those it inherits from its model. It needs a value for each axis, and its axis values must differ from its siblings' (`product.axis_combination_taken`, 409). An attribute option that a value selects cannot be removed (`attribute.option_in_use`, 409). Products and product models cannot be deleted; disable a product instead.
