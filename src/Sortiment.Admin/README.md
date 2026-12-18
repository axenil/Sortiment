# Sortiment.Admin

The admin UI of Sortiment: a Blazor Web App with interactive server rendering and MudBlazor (ADR 0023). It is a client of the public HTTP API and references no project of the PIM itself, so everything it does an integration can do too.

## Running it

The Aspire AppHost starts the admin with the API and the database, and creates a local account named `admin`:

```bash
dotnet run --project src/Sortiment.AppHost
```

Open the `admin` resource from the dashboard, and sign in as `admin` with the password from the `admin-password` parameter.

## Accounts

Until users and permissions arrive, the admin signs in accounts configured in its settings. Every account may do everything.

| Setting | Environment variable | Meaning |
|---|---|---|
| `Sortiment:Admin:Accounts:0:Name` | `Sortiment__Admin__Accounts__0__Name` | The name the first account signs in with. Names are compared without regard to case. Add more accounts with `1`, `2`, … |
| `Sortiment:Admin:Accounts:0:PasswordHash` | `Sortiment__Admin__Accounts__0__PasswordHash` | The hash of the account's password. The password itself is never stored. |

The admin does not start without at least one valid account. To hash a password, write it to the admin's `hash-password` command:

```bash
read -rs password && printf '%s\n' "$password" | dotnet Sortiment.Admin.dll hash-password
```

From source, use `dotnet run --project src/Sortiment.Admin -- hash-password` instead of `dotnet Sortiment.Admin.dll hash-password`.

Hashes use PBKDF2 with SHA-256 and 600 000 iterations, in the form `pbkdf2-sha256$<iterations>$<salt>$<hash>`.

## Reaching the API

The admin calls the API with a key of its own, which never reaches the browser. The AppHost generates it as the `admin-api-key` parameter and gives the API only its hash.

| Setting | Environment variable | Meaning |
|---|---|---|
| `Sortiment:Admin:Api:BaseAddress` | `Sortiment__Admin__Api__BaseAddress` | The address of the API, for example `https://pim.example.com`. With Aspire it names the service, `https+http://api`. |
| `Sortiment:Admin:Api:Key` | `Sortiment__Admin__Api__Key` | The API key that the admin sends. Configure its hash in the API, as for any other client. |

The admin does not start without both. The start page shows whether the API can be reached. A call that fails is retried once and then reported, so an editor does not wait long when the API is down.

## Sign-in

- A sign-in lasts eight hours from the last request, in an HTTP-only cookie that is sent only to the admin itself.
- Every page requires a signed-in account, except the sign-in page and the health checks.
- The cookie is protected with ASP.NET Core data protection. A deployment with more than one instance, or one that loses its file system on restart, needs to [persist the keys](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview) so that editors stay signed in.

## Pages

- **Channels** (under Settings): list, create and delete channels, add and remove their locales, and edit their labels.

Every change sends the version the page read. If someone else changed the same thing in the meantime, the page says so and offers to reload it, instead of overwriting their change. Errors from the API are shown next to the field they are about, or above the form.
