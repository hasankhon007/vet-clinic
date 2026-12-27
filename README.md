# Veterinary Clinic

Web application for running a veterinary clinic: owners, pets, appointments, prescriptions and payments.

Current state: users sign in through the UI and see the navigation of their role, and the API enforces the roles. An administrator manages employees and their login accounts and deactivates employees, manages owners, including their logins, adds pets to them, and maintains the price list of services and medications. An administrator also deletes owners and pets that have no open appointment; they leave the lists and search, and their past appointments stay readable. Veterinarians find and read owners and pets and read the price list. Staff browse appointments in a table filtered by status, date, veterinarian and pet, and an administrator books and reschedules them. On the page of an appointment, staff move it through its lifecycle, the assigned veterinarian records the weight, anamnesis, examination notes and diagnosis while it is in progress and adds services and medications from the price list, for which the appointment shows the total, and records prescriptions, an administrator records payments against the balance, marks the appointment paid and closes it, and reads the audit log of its changes. The page of a pet, also of a deleted one, shows staff its appointments with their diagnoses, its weight history and its vaccinations. A pet owner reads their own profile, pets, pet history and appointments, with prescriptions and payments, through the API; the pages of the pet owner are still placeholders, as are those of the other clinic features.

## Stack

- Backend: .NET 10 Web API, Clean Architecture (`Domain`, `Application`, `Infrastructure`, `WebApi`)
- Database: PostgreSQL 17 with EF Core migrations
- Frontend: React, TypeScript, Vite, Tailwind CSS, TanStack Query, React Router

## Prerequisites

- .NET 10 SDK
- Node.js 22.22.2 or later in the 22 line, 24.15 or later in the 24 line, or 26 or later
- Docker with Docker Compose, running. It provides the local database and the database for the integration tests.

## Configuration

Copy the example file and set your own values in `.env`. The file is ignored by git.

```bash
cp .env.example .env
```

| Variable | Purpose |
|----------|---------|
| `POSTGRES_PASSWORD` | Password of the local database. Used by Docker Compose. Use letters and digits only. |
| `ConnectionStrings__Database` | Connection string of the API. Takes the password from `POSTGRES_PASSWORD`. |
| `Jwt__SigningKey` | Key that signs the access tokens, at least 32 characters. Generate one with `openssl rand -hex 32`. |
| `Seed__Password` | Password of the seeded development accounts, at least 8 characters. |
| `Clinic__TimeZone` | Optional. IANA time zone of the clinic, `Asia/Tashkent` by default. It defines calendar dates, and the UI shows and accepts times in it. |

The API does not start when a variable it needs is missing or too short, or when the time zone is unknown. Put values that contain spaces or shell characters in quotes.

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

`curl http://localhost:5080/api/health` returns `Healthy`, or `Unhealthy` (503) when the database cannot be reached. The sign-in page at http://localhost:5173 shows `API status: online` when the API, its database and the UI are running. Sign in there with one of the development accounts below. The UI keeps you signed in until you sign out, close the browser tab, or the token expires.

Stop the database with `docker compose down`.

## Development accounts

In Development the API creates these accounts at startup if they do not exist. All use the password in `Seed__Password`. The pet owner account is linked to an owner record, `Seeded Pet Owner` with the phone `+998900000001`.

It also creates records that show what a pet owner may read. All are fictional:

- `Seeded Dog`, the pet of `Seeded Pet Owner`, with a closed appointment of 15 January 2026 with the seeded veterinarian, which has a diagnosis, a line item, a prescription and a payment. The price list gets the service `SEED-EXAM` and the medication `SEED-AMOX` for it.
- `Seeded Second Owner` (no login, phone `+998900000002`) with the pet `Seeded Cat`.

Their IDs are fixed: the dog is `5eed0000-0000-4000-8000-000000000001`, its appointment `...002`, the second owner `...003` and the cat `...004`. Records that exist already are not created again, also after they were edited or deleted.

| Role | Email |
|------|-------|
| Administrator | `admin@vetclinic.local` |
| Veterinarian | `vet@vetclinic.local` |
| Pet owner | `owner@vetclinic.local` |

Changing `Seed__Password` does not change accounts that already exist. To create them again, remove the data with `docker compose down -v`.

## Sign in to the API

```bash
# Returns accessToken, valid for 8 hours. Uses the variables exported from .env.
curl -s http://localhost:5080/api/auth/login \
  -H 'Content-Type: application/json' \
  -d "{\"email\":\"admin@vetclinic.local\",\"password\":\"$Seed__Password\"}"

# The signed-in user. Put the token in TOKEN first.
curl -s http://localhost:5080/api/auth/me -H "Authorization: Bearer $TOKEN"
```

Every endpoint except `/api/health` and `/api/auth/login` requires a token.

A pet owner may call these reads only, and gets their own records that are not deleted:

- `GET /api/owners` (their own record) and `GET /api/owners/{id}`
- `GET /api/pets`, `GET /api/pets/{id}` and `GET /api/pets/{id}/history`
- `GET /api/appointments` and `GET /api/appointments/{id}`, which has the line items, prescriptions and payments

A record of another owner, a deleted pet and its appointments, and an unknown ID all answer 404. Every other endpoint answers 403.

## Build and test

```bash
dotnet build backend/VetClinic.slnx
dotnet test backend/VetClinic.slnx
npm --prefix frontend run build
npm --prefix frontend run lint
npm --prefix frontend test
```

The frontend commands need `npm --prefix frontend install` first. The frontend tests run once and need neither the API nor Docker.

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
