# CodeSnippets

A C# .NET 10 solution with practical examples of modern C# features and patterns, split into two projects: a console app and a minimal API.

## Solution Structure

```
CodeSnippets/
├── CodeSnippets.csproj          # Console app — run examples in the terminal
├── CodeSnippets.Api/            # Minimal API — test examples via HTTP requests
│   ├── app.http                 # HTTP file with ready-to-use test requests
│   └── http-client.env.json     # Environment config (dev, dev-https)
└── CodeSnippets.slnx            # Solution file (both projects)
```

## Examples

### 1. Record Struct — Value-Type Equality

**Console:** `Person.cs`, `Program.cs`
**API:** `GET /persons/compare`, `POST /persons`

Demonstrates how `record struct` provides built-in value-based equality. Two `Person` instances with the same `Name` and `Age` are considered equal using `==`, without needing to override `Equals` or `GetHashCode` manually.

**What you'll learn:**
- Declaring a `record struct` with positional parameters
- Value-based equality comparison vs reference-based equality
- How record structs differ from regular structs and classes

---

### 2. CancellationToken — Cooperative Task Cancellation

**Console:** `CancellationTokenExample.cs`
**API:** `GET /tasks/long-running`, `GET /tasks/with-timeout/{seconds}`

Shows how to use `CancellationTokenSource` and `CancellationToken` to cancel a long-running async operation after a timeout.

**What you'll learn:**
- Creating a `CancellationTokenSource` with an automatic timeout (`CancelAfter`)
- Passing `CancellationToken` to async methods
- Checking for cancellation with `ThrowIfCancellationRequested`
- Handling `OperationCanceledException` gracefully

---

### 3. Primary Constructors — Less Boilerplate, Same Power

**Console:** `PrimaryConstructorExample.cs`
**API:** `POST /orders`, `GET /orders/discount/{percentage}`

Compares the traditional constructor pattern (private fields + explicit constructor) with C# 12 primary constructors. Includes examples of dependency injection, validation, derived state, and inheritance.

**What you'll learn:**
- Side-by-side comparison: traditional constructor vs primary constructor
- How primary constructors reduce boilerplate in service classes
- Validating parameters and initializing properties directly from constructor parameters
- Chaining primary constructors with base class constructors via inheritance

---

### 4. AppSettings Configuration — Reading Config from JSON

**Console:** `AppSettingsExample.cs`, `appsettings.json`, `appsettings.Development.json`
**API:** `GET /config/appsettings`, `GET /config/database`, `GET /config/notifications`

Demonstrates how to read configuration from JSON files and bind sections to strongly-typed classes. The console app sets up `ConfigurationBuilder` manually, while the API uses the built-in `WebApplication.CreateBuilder` pipeline.

**What you'll learn:**
- Building a configuration pipeline with `ConfigurationBuilder` (JSON + environment variables)
- Reading individual values with the `Section:Key` syntax
- Binding entire config sections to POCOs using `GetSection().Get<T>()`
- Binding nested sections (e.g., `Notifications:Email`)
- Environment-specific overrides (`appsettings.Development.json` overrides `appsettings.json`)

---

### 5. Yield & Iterator Methods — Lazy Generation and Async Streaming

**Console:** `YieldExample.cs`
**API:** `GET /iterators/multiples/{count}`, `GET /iterators/logs/{count}`

Demonstrates how `yield return` and `yield break` enable lazy evaluation in synchronous iterators (`IEnumerable<T>`), and how `async IAsyncEnumerable<T>` extends this pattern to asynchronous streaming scenarios. Inspired by real-world patterns like paginated API consumption and log streaming.

**What you'll learn:**
- Using `yield return` to produce values lazily, one at a time
- Using `yield break` to stop iteration early based on a condition
- Understanding lazy evaluation — iterator body only runs when consumed
- Declaring `async IAsyncEnumerable<T>` methods for async streaming
- Using `await foreach` to consume async streams
- Supporting cancellation in async iterators with `[EnumeratorCancellation]`

---

### 6. HTTP File Testing — Testing APIs from Your IDE

**API:** `CodeSnippets.Api/app.http`, `CodeSnippets.Api/http-client.env.json`

Provides a `.http` file with ready-to-use requests for every API endpoint, organized by example. Includes an environment config file that defines `baseUrl` for `dev` and `dev-https` profiles.

**What you'll learn:**
- Using `.http` files to test endpoints directly from VS Code or Visual Studio
- Defining environment variables in `http-client.env.json`
- Organizing test requests by feature

---

### 7. Result Pattern — Errors as Data, Not Exceptions

**Console:** `ResultPatternExample.cs`
**API:** `POST /customers/register`, `GET /customers/loyalty-tier/{age}`

Demonstrates a reusable `Result<T>` type that models success *or* failure as a return value instead of throwing for expected, recoverable outcomes (validation, business rules). Exceptions are reserved for truly exceptional situations.

**What you'll learn:**
- Building a `Result<T>` with a lightweight `readonly record struct Error`
- Implicit conversions so callers write `return value;` or `return error;` directly
- `Match` to force exhaustive handling of both success and failure
- `Bind` for railway-oriented composition — the first failure short-circuits the chain
- Translating a `Result` into the right HTTP status code at the API edge (201 vs 400)

---

### 8. Options Pattern — Typed, Validated Configuration

**Console:** `OptionsPatternExample.cs`
**API:** `GET /config/weather-api`

The idiomatic upgrade over reading raw `IConfiguration["..."]` strings (Example 4). Configuration becomes a strongly-typed object, validated once, and injected wherever it's needed.

**What you'll learn:**
- Registering options with `AddOptions<T>().Bind(...).ValidateDataAnnotations()`
- Validating with data-annotation attributes (`[Required]`, `[Range]`, `[Url]`)
- `ValidateOnStart()` to fail fast at startup (API) vs lazy validation on first access (console)
- The three consumer interfaces and when to use each:
  - `IOptions<T>` — singleton, computed once, never reloads
  - `IOptionsSnapshot<T>` — scoped, recomputed per request
  - `IOptionsMonitor<T>` — singleton with live reload + change notifications
- Catching `OptionsValidationException` when bound config is invalid

---

### 9. DI Service Lifetimes — Transient vs Scoped vs Singleton

**Console:** `ServiceLifetimesExample.cs`
**API:** `GET /di/lifetimes`

Registers the *same* implementation under three lifetimes and compares instance Ids across resolutions and scopes to make the differences visible.

**What you'll learn:**
- `AddTransient` (new every resolution), `AddScoped` (one per scope/request), `AddSingleton` (one for the app's lifetime)
- Using marker interfaces to register one class three ways
- Observing the behavior: Transient differs every time, Scoped is stable within a scope, Singleton is constant everywhere
- The **captive dependency** bug (a Scoped service resolved from the root provider) and catching it with `ValidateScopes`

---

### 10. EF Core Features — Five Things You Need to Know

**Console:** `EfCore/Document.cs`, `EfCore/DocumentStatusType.cs`, `EfCore/SnippetsDbContext.cs`, `EfCore/EfCoreFeaturesExample.cs`
**API:** `GET /documents/{id}/split`, `POST /documents/archive-older-than/{days}`, `GET /documents/{id}/raw`, `DELETE /documents/purge-failed`, `GET /documents?includeDeleted=true`, `POST /documents/reseed`

The repo's first database-backed example. It runs against **SQL Server LocalDB** (ships with Visual Studio — no install) using a `Document` domain that mirrors a real-world API. The database is created and seeded automatically on startup, so it just works. Watch the console for the SQL EF generates for each feature.

**What you'll learn:**
- **Query splitting** (`AsSplitQuery()`) — turn one JOIN with a collection `Include` into separate queries to avoid the cartesian explosion of duplicated parent rows
- **Bulk updates** (`ExecuteUpdate()`) — a single `UPDATE` for many rows, no entities loaded; bypasses the change tracker, so wrap it in a transaction
- **Raw SQL** (`FromSql()`) — hand-written SQL returning mapped entities, with safe parameterization, using SQL Server's `WITH (UPDLOCK, ROWLOCK)` hint (the `SELECT ... FOR UPDATE` equivalent)
- **Bulk deletes** (`ExecuteDelete()`) — a single `DELETE` for many rows, also bypassing the change tracker
- **Ignoring query filters** (`IgnoreQueryFilters()`) — a global soft-delete filter hides rows automatically; opt back out for admin/cleanup views (use with caution)

> Requires SQL Server LocalDB (`(localdb)\MSSQLLocalDB`). The console and API use separate databases (`CodeSnippets_EfCore` and `CodeSnippets_EfCore_Api`) so they never collide.

---

## How to Run

### Console App

```bash
dotnet run --project CodeSnippets.csproj
```

With Development environment overrides:

```bash
DOTNET_ENVIRONMENT=Development dotnet run --project CodeSnippets.csproj
```

### Minimal API

```bash
dotnet run --project CodeSnippets.Api/CodeSnippets.Api.csproj
```

Then open `CodeSnippets.Api/app.http` in your IDE and send requests, or browse to `https://localhost:7021/scalar/v1` for the interactive API docs.

## Why Scalar instead of Swagger (Swashbuckle)?

Starting in .NET 9, Microsoft removed Swashbuckle from the ASP.NET Core templates and replaced it with `Microsoft.AspNetCore.OpenApi` for OpenAPI document generation. However, that package doesn't include a UI. **Scalar** fills that gap:

- **Native integration** — works directly with `MapOpenApi()`, no duplicate setup required
- **Minimal configuration** — one line (`app.MapScalarApiReference()`) vs three calls for Swashbuckle (`AddSwaggerGen`, `UseSwagger`, `UseSwaggerUI`)
- **Actively maintained** — Swashbuckle's update cadence has been inconsistent and fell behind on newer .NET versions
- **Modern UI** — better code samples, dark mode, and cleaner layout out of the box

Swashbuckle still works if added manually, but Scalar is the recommended path forward for .NET 9+.

## Tech Stack

- **C# / .NET 10.0**
- **Microsoft.Extensions.Configuration** (console app AppSettings example)
- **Microsoft.Extensions.DependencyInjection** (DI lifetimes example)
- **Microsoft.Extensions.Options** + `.DataAnnotations` (Options pattern example)
- **Entity Framework Core 9** + **SQL Server LocalDB** (EF Core features example)
- **ASP.NET Core Minimal API** (API project)
- **Scalar** (interactive API documentation)
