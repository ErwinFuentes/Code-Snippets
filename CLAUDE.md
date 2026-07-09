# CLAUDE.md

Guidance for working in the **CodeSnippets** repository.

## What this is

An **educational / proof-of-concept (POC) repository** that showcases modern C# language
features and ASP.NET Core minimal-API patterns. It is **not** a production application —
the goal is clear, self-contained examples, each demonstrated **twice**: once as a console
program and once as an HTTP endpoint.

When adding or changing code, optimize for **clarity and teaching value** over abstraction
or production hardening.

## Solution layout

`CodeSnippets.slnx` ties two projects together:

| Project | SDK / Type | Purpose |
|---------|-----------|---------|
| `CodeSnippets.csproj` (root) | `Microsoft.NET.Sdk`, console `Exe` | Run each example from the terminal |
| `CodeSnippets.Api/` | `Microsoft.NET.Sdk.Web`, minimal API | Exercise the same examples over HTTP |

The root console project **explicitly excludes** the `CodeSnippets.Api/**` folder from
compilation (see `CodeSnippets.csproj`), so the two projects do not share source files —
each one redefines the types it needs.

## The six examples

Each concept has a console file (root) and matching API endpoints (`CodeSnippets.Api/Program.cs`).

| # | Concept | Console file(s) | API endpoints |
|---|---------|-----------------|---------------|
| 1 | `record struct` value equality | `Person.cs`, `Program.cs` | `GET /persons/compare`, `POST /persons` |
| 2 | `CancellationToken` cooperative cancellation | `CancellationTokenExample.cs` | `GET /tasks/long-running`, `GET /tasks/with-timeout/{seconds}` |
| 3 | Primary constructors (C# 12) | `PrimaryConstructorExample.cs` | `POST /orders`, `GET /orders/discount/{percentage}` |
| 4 | AppSettings / configuration binding | `AppSettingsExample.cs`, `appsettings*.json` | `GET /config/appsettings`, `/config/database`, `/config/notifications` |
| 5 | `yield` iterators + `async IAsyncEnumerable<T>` | `YieldExample.cs` | `GET /iterators/multiples/{count}`, `GET /iterators/logs/{count}` |
| 6 | `.http` file API testing | — | `CodeSnippets.Api/app.http`, `http-client.env.json` |
| 7 | Result pattern (errors as data) | `ResultPatternExample.cs` | `POST /customers/register`, `GET /customers/loyalty-tier/{age}` |
| 8 | Options pattern (typed/validated config) | `OptionsPatternExample.cs` | `GET /config/weather-api` |
| 9 | DI service lifetimes | `ServiceLifetimesExample.cs` | `GET /di/lifetimes` |
| 10 | EF Core features (split query, ExecuteUpdate/Delete, FromSql, IgnoreQueryFilters) | `EfCore/Document.cs`, `EfCore/DocumentStatusType.cs`, `EfCore/SnippetsDbContext.cs`, `EfCore/EfCoreFeaturesExample.cs` | `GET /documents/{id}/split`, `POST /documents/archive-older-than/{days}`, `GET /documents/{id}/raw`, `DELETE /documents/purge-failed`, `GET /documents?includeDeleted=true`, `POST /documents/reseed` |

The console entry point (`Program.cs`) is top-level statements that call each
`*Example.Run()` / `RunAsync()` in sequence. The API entry point
(`CodeSnippets.Api/Program.cs`) maps all endpoints and declares its demo types
(`Person`, `Order`, `OrderRequest`, `Discount`, `Result<T>`, `Error`, `Customer`,
`WeatherApiOptions`, the `*Operation` lifetime types, the EF Core `Document` /
`DocumentTag` / `DocumentStatusType` / `SnippetsDbContext`, …) at the bottom of the file.
Because the two projects don't share source, these types are duplicated in
`CodeSnippets.Api/Program.cs` and the console `*.cs` files — keep them in sync.

## EF Core features example (#10)

Example 10 is the only **database-backed** example. Key facts:

- **Provider:** SQL Server **LocalDB** (`(localdb)\MSSQLLocalDB`) — ships with Visual Studio,
  no install. The connection string is a `const` on `SnippetsDbContext`. The console and API
  use **separate databases** (`CodeSnippets_EfCore` / `CodeSnippets_EfCore_Api`) so they don't collide.
- **Schema/data:** created and seeded automatically via `EnsureDeleted()` + `EnsureCreated()`
  in `SnippetsDbContext.ResetAndSeed()` (no EF migrations). The console reseeds each run; the API
  reseeds on startup and exposes `POST /documents/reseed`.
- **Domain:** `Document` mirrors the real `FahEvolution.Document.Api` schema (Id/Filename/Extension/
  UriLocation/Status/CreatedAt/UpdatedAt, `Status` persisted as a string via `EnumToStringConverter`),
  plus a `DocumentTag` child collection (for split query) and an `IsDeleted` flag (for the global query filter).
- **The five features:** `AsSplitQuery`, `ExecuteUpdate`, `FromSql` (with the SQL Server
  `WITH (UPDLOCK, ROWLOCK)` hint), `ExecuteDelete`, and `IgnoreQueryFilters` (a global soft-delete filter).
  A matching query filter is defined on **both** `Document` and `DocumentTag` to keep the required
  relationship consistent under the filter.
- **Package:** `Microsoft.EntityFrameworkCore.SqlServer` **9.0.3** in both projects (aligns with the
  repo's existing `Microsoft.Extensions.*` 9.0.3 pins; avoids the EF 10 → Extensions 10 downgrade conflict).

## Tech stack

- **C# / .NET 10.0** — `Nullable` and `ImplicitUsings` enabled in both projects.
- Console config example: `Microsoft.Extensions.Configuration.{Json,EnvironmentVariables,Binder}` v9.0.3.
- Console DI/Options examples: `Microsoft.Extensions.DependencyInjection`,
  `Microsoft.Extensions.Options.ConfigurationExtensions`,
  `Microsoft.Extensions.Options.DataAnnotations` v9.0.3. (The API gets these from the
  ASP.NET Core shared framework — no explicit `PackageReference` needed there.)
- EF Core features example: `Microsoft.EntityFrameworkCore.SqlServer` v9.0.3 in **both**
  projects (against SQL Server LocalDB). See the "EF Core features example (#10)" section below.
- API: `Microsoft.AspNetCore.OpenApi` (10.0 preview) + **Scalar.AspNetCore** for docs UI.
  - Scalar is used **instead of Swagger/Swashbuckle** — .NET 9+ dropped Swashbuckle from the
    templates; Scalar integrates with `MapOpenApi()` in one line. See README "Why Scalar" section.
  - OpenAPI + Scalar are mapped **only in the Development environment**.

## Conventions

- Endpoints use `.WithName(...)` and `.WithTags(...)`; tags group endpoints by example in Scalar.
- Demo types are `record` / `record struct` where value semantics illustrate the point.
- Validation throws `ArgumentOutOfRangeException` (e.g. `Discount`) and endpoints translate it
  to `Results.BadRequest`.
- Keep new examples in the same dual console-plus-API shape, and document them in `README.md`
  (which is the user-facing catalog of examples).

## How to run

Console app:
```bash
dotnet run --project CodeSnippets.csproj
# with Development overrides:
DOTNET_ENVIRONMENT=Development dotnet run --project CodeSnippets.csproj
```

Minimal API:
```bash
dotnet run --project CodeSnippets.Api/CodeSnippets.Api.csproj
```
Then open `CodeSnippets.Api/app.http` in the IDE, or browse to
`https://localhost:7021/scalar/v1` for interactive docs.

> Platform note: the dev environment is **Windows + PowerShell**. The `DOTNET_ENVIRONMENT=...`
> inline syntax above is bash; in PowerShell use `$env:DOTNET_ENVIRONMENT='Development'` first.
