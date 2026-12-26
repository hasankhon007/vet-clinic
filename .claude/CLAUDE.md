# Veterinary Clinic

Web application for one veterinary clinic: owners, pets, appointments, prescriptions and payments.

## Sources of truth

1. `TASK.md`: requirements. It wins over everything else.
2. `context/PLAN.md`: increments and architecture decisions.
3. `.claude/rules/`: conventions for backend code, tests, UI and configuration.

`context/PROGRESS.md` records what was actually built. If two sources conflict and the conflict would change behaviour, stop and ask. Otherwise follow the higher one and report the conflict.

## Structure

- `backend/src/VetClinic.Domain`: entities, state machine, business rules. References no other project.
- `backend/src/VetClinic.Application`: use cases and interfaces. References Domain only.
- `backend/src/VetClinic.Infrastructure`: EF Core, authentication, external concerns. References Application.
- `backend/src/VetClinic.WebApi`: endpoints and composition root. References Application and Infrastructure.
- `backend/tests`: backend unit and integration tests.
- `frontend`: React, TypeScript, Vite. Calls the API through the `/api` proxy.

## Commands

Run from the repository root.

```bash
# Backend
dotnet build backend/VetClinic.slnx
dotnet test backend/VetClinic.slnx
dotnet test backend/VetClinic.slnx --filter "FullyQualifiedName~<name>"
dotnet run --project backend/src/VetClinic.WebApi

# Frontend
npm --prefix frontend run build
npm --prefix frontend run lint
npm --prefix frontend test
npm --prefix frontend run dev
```

Integration tests need Docker running. The test projects and the frontend `test` script exist only once an increment has added them.

Once an increment has added `.env`, export its variables before running the API: `set -a; source .env; set +a`

## Working rules

- Work on one increment at a time, through `/implement-increment <number>`.
- Make the smallest change that meets the requirement. Do not refactor unrelated code or add features from a later increment.
- Pair every behaviour change with a test.
- Never make a check pass by deleting, skipping or weakening a test.
- Add a dependency only when `TASK.md`, the plan or the current increment needs it, and record the reason in `context/PROGRESS.md`.
- State assumptions instead of hiding them.
- Do not commit or push unless the user asks.
- Never commit secrets.
