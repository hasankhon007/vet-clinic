# Implementation Progress

What each increment really built, with its test results. `context/PLAN.md` holds the plan and the status of each increment. New entries go at the end.

## Increment 1: Backend foundation: database, errors, test projects

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - `compose.yaml` (service `db`, `postgres:17`, bound to 127.0.0.1:5432), `.env.example` (`POSTGRES_PASSWORD`, `ConnectionStrings__Database`), `.config/dotnet-tools.json` (`dotnet-ef` 10.0.16).
  - `AppDbContext` in `Infrastructure/Persistence`, empty migration `InitialCreate`, `AddInfrastructure(configuration)` and `MigrateDatabaseAsync()` in `Infrastructure/DependencyInjection.cs`.
  - `ValidationException`, `NotFoundException`, `ForbiddenException`, `ConflictException` in `Application/Errors`; `ApplicationExceptionHandler` in `WebApi/Errors`; status code pages for bodiless error responses.
  - `/api/health` now checks the database. No business endpoints, tables or screens.
  - `VetClinic.Domain.Tests` and `VetClinic.IntegrationTests` (`ApiFixture`, one PostgreSQL container per run).
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 1 passed, Integration 12 passed, 0 failed, 0 skipped. Before the increment there were no test projects and the build succeeded.
- **Criteria:**
  - Build: `dotnet build backend/VetClinic.slnx` succeeded with 0 warnings and 0 errors.
  - Tests: `HealthTests.Health_with_a_migrated_database_returns_200_Healthy` and `ProblemDetailsTests.Unhandled_application_error_returns_its_status_as_problem_details` (409 case) pass.
  - Run by the README: on a copy of `git ls-files -co --exclude-standard`, with `.env` from `.env.example`, `docker compose up -d --wait` and `dotnet run`, `curl /api/health` returned `Healthy` 200; after `docker compose stop db` it returned `Unhealthy` 503. A throwaway Compose project name was used and its volume removed.
  - Secrets: `git grep --untracked` for password, secret, key and token assignments found only the placeholder in `.env.example`, variable references and code identifiers.
- **Manual checks:** none
- **Decisions and deviations:**
  - Packages: `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4 (database provider), `Microsoft.EntityFrameworkCore.Relational` 10.0.16 (keeps EF Core on one version), `...HealthChecks.EntityFrameworkCore` 10.0.16 (database health check), `Microsoft.EntityFrameworkCore.Design` 10.0.16 (migrations tooling), `Microsoft.AspNetCore.Mvc.Testing` 10.0.16, `Testcontainers.PostgreSql` 4.17.0, `xunit.v3` 3.2.2, `xunit.runner.visualstudio` 3.1.5, `Microsoft.NET.Test.Sdk` 18.0.1 (tests). EF Core 11 was not used because it does not target .NET 10.
  - The connection string in `.env.example` refers to `${POSTGRES_PASSWORD}`, so the password is filled in once.
  - The README uses `docker compose up -d --wait`, so the API does not start before the database accepts connections.
  - The Domain test project checks that Domain references only the base class library, as there are no domain types yet.
- **For later increments:**
  - Throw the `Application/Errors` types for 400, 403, 404 and 409; their messages are returned to the client as `detail`. `ValidationException` takes errors keyed by field name.
  - Integration tests take `ApiFixture` as a constructor argument. The database is shared by the whole run, so each test must create its own data.
  - `dotnet ef` commands need the variables from `.env` exported. On an empty database EF Core logs one failed `__EFMigrationsHistory` query at startup; this is expected.
