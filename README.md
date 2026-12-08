# Shipyard for .NET

A real-time team task tracker: projects, tasks, a Kanban board, comments, checklists, attachments, reviews,
notifications, exports, webhooks and reports. It is a feature-for-feature port of the Laravel-for-Go reference app
(`../laravel/laravel-go`) to **ASP.NET Core 10 + EF Core + Angular**. [`docs/PARITY.md`](docs/PARITY.md) tracks
every ported feature.

## Run it

Requirements: .NET 10 SDK, Node 24, Docker, and the Aspire CLI.

```bash
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$HOME/.dotnet/tools:$PATH   # if `dotnet` isn't found
aspire run
```

That one command starts Postgres (with pgAdmin), Redis, Mailpit, the API and the Angular dev server, and opens the
Aspire dashboard (logs, traces, metrics, and links to every resource).

| What                   | Where                                                |
| ---------------------- | ---------------------------------------------------- |
| App                    | http://localhost:4280                                |
| API + Scalar reference | http://localhost:5280/scalar                         |
| Hangfire dashboard     | http://localhost:4280/hangfire (admins)              |
| Mailpit (all email)    | from the Aspire dashboard                            |
| pgAdmin                | http://localhost:5281                                |

Demo accounts (password `password`): `test@example.com` (admin), `abigail@example.com`, `james@example.com`.
In Development the API migrates and seeds the database on startup.

Ports 8004, 8006 and 8008 are deliberately avoided.

### Without Aspire

Start Postgres and Redis yourself (or set `Cache:Driver=memory`), then:

```bash
dotnet run --project src/Shipyard.Api          # http://localhost:5280
npm --prefix web start                          # http://localhost:4280, proxies /api to :5280
```

In VS Code, **F5** offers "Aspire: run everything" and "API only" (see `.vscode/launch.json`).

### File storage

Uploads go to `src/Shipyard.Api/storage/` by default (`Storage:Driver=local`). Set `Storage:Driver=s3` with
`Storage:ServiceUrl` / keys to use S3 or any S3-compatible store. MinIO is wired in the AppHost but off by default,
because MinIO no longer publishes free images on Docker Hub or Quay: set the AppHost setting
`Storage:MinioImage` to an image you trust to turn it on.

## Tests

```bash
dotnet test --project tests/Shipyard.Api.Tests   # HTTP feature tests, real Postgres via Testcontainers
npm --prefix web test                            # Angular unit tests (Vitest)
npm --prefix web run lint
```

Each API test gets an empty database (Respawn), a fake clock (`FakeTimeProvider`), a fake mailer, a fake queue
and in-memory storage.

## Console commands

The API project doubles as the console app (like `php artisan`), so commands share its configuration and services:

```bash
dotnet run --project src/Shipyard.Api -- list
dotnet run --project src/Shipyard.Api -- users:promote ada@example.com
dotnet run --project src/Shipyard.Api -- api-tokens:issue ada@example.com
dotnet run --project src/Shipyard.Api -- tasks:overdue --days 2      # exits 1 when anything is overdue
dotnet run --project src/Shipyard.Api -- migrate
dotnet run --project src/Shipyard.Api -- db:seed
```

**Why a CLI mode instead of a separate console project?** A second project would need its own copy of every service
registration and configuration source. With a CLI mode, `Program.cs` checks whether the first argument is a known
command and, if so, runs it with System.CommandLine inside the same container the web app uses.

## Regenerating the Angular API client

`dotnet build` of the API writes `web/openapi/shipyard.json`. Then:

```bash
npm --prefix web run api:generate     # @hey-api/openapi-ts → web/src/app/core/api/generated
```

## Layout

```
src/Shipyard.AppHost         Aspire orchestration (Laravel: Sail / docker-compose)
src/Shipyard.ServiceDefaults OpenTelemetry, Serilog, health checks, resilience
src/Shipyard.Api
  Features/<Feature>/        one file per use case: request record, validator, handler, endpoint mapping
  Domain/                    entities, enums, domain events
  Infrastructure/            EF Core, auth, mail, jobs, realtime, storage, feature flags
  Cli/                       console commands
tests/Shipyard.Api.Tests     xUnit v3 feature tests
web/                         Angular 22 (standalone, zoneless, signals) + Spartan UI + Tailwind v4
```

## Laravel → .NET concept map

| Laravel                                   | Here                                                                                     |
| ----------------------------------------- | ---------------------------------------------------------------------------------------- |
| `routes/web.php`, controllers             | Minimal API endpoints, one static class per use case, grouped with `MapGroup`            |
| Form requests                             | FluentValidation `AbstractValidator<Request>` + a `.Validate<T>()` endpoint filter → 422  |
| Eloquent models, migrations               | EF Core entities + `IEntityTypeConfiguration`, `dotnet ef migrations add`                |
| Query scopes, `paginate()`                | LINQ extension methods, `.Select()` projections, `ToPaginatedAsync()`                    |
| `DB::select` for reports                  | Dapper over the same connection                                                          |
| Seeders + factories                       | EF Core `UseSeeding` + Bogus; test factories in `tests/.../Factories.cs`                  |
| Service container / providers             | `IServiceCollection` registrations in `ServiceRegistration.cs` (singleton/scoped/transient) |
| Middleware                                | ASP.NET Core middleware (`Pipeline.cs`) and endpoint filters                              |
| `auth`, `guest`, `verified` middleware     | Authorization policies on endpoint groups; Angular route guards mirror them             |
| Sessions + Sanctum SPA auth               | ASP.NET Core Identity cookie + antiforgery (`XSRF-TOKEN` cookie → `X-XSRF-TOKEN` header) |
| Personal access tokens                    | A custom `ApiToken` authentication handler (`Bearer shp_…`)                              |
| Policies / Gates                          | Resource-based `IAuthorizationHandler`s, called through a small `Gate` service           |
| `throttle` middleware                     | `Microsoft.AspNetCore.RateLimiting` policies                                             |
| Events + listeners                        | Domain events collected by the `DbContext` and dispatched after `SaveChanges`            |
| Queued jobs, `schedule`                   | Hangfire (Postgres storage), recurring jobs, `/hangfire` dashboard                       |
| Mailables + Blade mail views              | Mailable records + Razor component templates rendered with `HtmlRenderer`, sent by MailKit |
| Notifications (database + mail)           | `INotifier`: an inbox row, a SignalR push and an optional queued mail                    |
| Broadcasting / Echo / presence channels   | SignalR hub with channel groups, presence tracking and whispers                          |
| Cache (`remember`, Redis)                 | `HybridCache` (memory L1 + Redis L2)                                                     |
| `Storage` facade                          | `IFileStorage` with local, S3 and in-memory drivers                                      |
| Pennant feature flags                     | Microsoft.FeatureManagement with a DB-backed filter and an admin page                    |
| `config/*.php` + `.env`                   | `appsettings*.json`, environment variables, `dotnet user-secrets`                        |
| `php artisan`                             | `dotnet run --project src/Shipyard.Api -- <command>`                                     |
| Exception handler                         | `IExceptionHandler` → RFC 7807 ProblemDetails                                            |
| Inertia pages + shared props              | Angular routes + `GET /api/session`                                                      |
| Telescope / logs                          | Serilog + OpenTelemetry in the Aspire dashboard                                          |
| PHPUnit feature tests, `RefreshDatabase`  | xUnit v3 + `WebApplicationFactory` + Testcontainers + Respawn                            |
