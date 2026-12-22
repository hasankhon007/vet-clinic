# Veterinary Clinic

Web application for running a veterinary clinic: owners, pets, appointments, prescriptions and payments.

Current state: project skeleton and planning artifacts only. No clinic features are implemented yet.

## Stack

- Backend: .NET 10 Web API, Clean Architecture (`Domain`, `Application`, `Infrastructure`, `WebApi`)
- Frontend: React, TypeScript, Vite

## Run

Requires the .NET 10 SDK and Node.js 22.12 or later.

```bash
# Terminal 1: API on http://localhost:5080
cd backend
dotnet run --project src/VetClinic.WebApi

# Terminal 2: UI on http://localhost:5173
cd frontend
npm install
npm run dev
```

The page shows `API status: online` when both are running.

## Build

```bash
dotnet build backend/VetClinic.slnx
npm --prefix frontend run build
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
