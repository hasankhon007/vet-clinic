# Veterinary Clinic

`TASK.md` holds the requirements. `context/PLAN.md` holds the implementation plan. If they conflict, `TASK.md` wins.

## Structure

- `backend/src/VetClinic.Domain`: entities, state machine, business rules. References no other project.
- `backend/src/VetClinic.Application`: use cases and interfaces. References Domain only.
- `backend/src/VetClinic.Infrastructure`: EF Core, authentication, external concerns. References Application.
- `backend/src/VetClinic.WebApi`: endpoints and composition root.
- `frontend`: React, TypeScript, Vite. Calls the API through the `/api` proxy.

## Commands

```bash
dotnet build backend/VetClinic.slnx
dotnet run --project backend/src/VetClinic.WebApi
npm --prefix frontend run build
npm --prefix frontend run lint
```

## Working rules

- Make the smallest change that meets the requirement. Do not refactor unrelated code.
- Pair every behaviour change with a test.
- Keep appointment transition rules in one place in the Domain project.
- State assumptions instead of hiding them.
- Never commit secrets.
