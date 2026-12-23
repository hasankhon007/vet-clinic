# Veterinary Clinic

Web application for running a veterinary clinic: owners, pets, appointments, prescriptions and payments.

Current state: backend foundation (database, error responses, test projects). No clinic features are implemented yet.

## Stack

- Backend: .NET 10 Web API, Clean Architecture (`Domain`, `Application`, `Infrastructure`, `WebApi`)
- Database: PostgreSQL 17 with EF Core migrations
- Frontend: React, TypeScript, Vite

## Prerequisites

- .NET 10 SDK
- Node.js 22.12 or later
- Docker with Docker Compose, running. It provides the local database and the database for the integration tests.

## Configuration

Copy the example file and set your own database password in `.env`. The file is ignored by git.

```bash
cp .env.example .env
```

| Variable | Purpose |
|----------|---------|
| `POSTGRES_PASSWORD` | Password of the local database. Used by Docker Compose. Use letters and digits only. |
| `ConnectionStrings__Database` | Connection string of the API. Takes the password from `POSTGRES_PASSWORD`. |

Docker Compose reads `.env` by itself, but `dotnet run` does not. Export the variables in the shell that runs the API:

```bash
set -a; source .env; set +a
```

The database keeps the password it was first created with. To change it, remove the data with `docker compose down -v`.

## Run

Run from the repository root.

```bash
# Terminal 1: database on localhost:5432, then API on http://localhost:5080
set -a; source .env; set +a
docker compose up -d --wait
dotnet run --project backend/src/VetClinic.WebApi

# Terminal 2: UI on http://localhost:5173
npm --prefix frontend install
npm --prefix frontend run dev
```

In Development the API applies database migrations at startup, so the database must be running before it starts.

`curl http://localhost:5080/api/health` returns `Healthy`, or `Unhealthy` (503) when the database cannot be reached. The page shows `API status: online` when the API, its database and the UI are running.

Stop the database with `docker compose down`.

## Build and test

```bash
dotnet build backend/VetClinic.slnx
dotnet test backend/VetClinic.slnx
npm --prefix frontend run build
```

The integration tests start their own PostgreSQL container and need only Docker, not `.env`.

## Database migrations

With the variables exported:

```bash
dotnet tool restore
dotnet ef migrations add <Name> \
  --project backend/src/VetClinic.Infrastructure \
  --startup-project backend/src/VetClinic.WebApi \
  --output-dir Persistence/Migrations
```

## AI workflow

| Artifact | Purpose |
|----------|---------|
| `TASK.md` | Requirements, the source of truth |
| `.claude/agents/planner.md` | Agent that creates or revises the plan |
| `.claude/skills/create-plan` | `/create-plan`: checks `TASK.md`, then launches the planner |
| `.claude/skills/review-plan` | `/review-plan`: compares the plan with `TASK.md` and gives a verdict |
| `.claude/skills/revise-plan` | `/revise-plan`: has the planner fix the review findings |
| `context/PLAN.md` | Generated plan |
| `context/PLAN_REVIEW.md` | Generated review |
