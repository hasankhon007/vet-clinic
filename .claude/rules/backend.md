---
paths:
  - "backend/src/**/*.cs"
---

# Backend code

## Layers

- Put business rules in Domain, orchestration in Application, and database or security code in Infrastructure.
- Endpoints only translate HTTP: read input, call Application, return a response. They contain no business rules.
- Never return an EF Core entity from an endpoint. Use request and response types.

## Domain

- The state machine component alone decides whether a transition is allowed. Other code calls it and never compares statuses to decide a transition. Editing guards, such as `BR-5` and `BR-6`, may check the status, inside Domain.
- Entities protect their own rules. Change state through methods, not public setters.
- Use `decimal` for money and quantities, never `double` or `float`.
- Get the current time from an injected `TimeProvider`, never from `DateTime.Now` or `DateTime.UtcNow`.

## Data access

- Use async methods and pass the `CancellationToken` through.
- Use no-tracking projections for reads. Paginate only the lists for which `TASK.md` or the plan requires pagination, and do it in the database.
- Save a change and its audit entry in the same transaction.
- Enforce uniqueness and overlap rules with a database constraint, because two requests can arrive together. Turn the violation into a 409. An extra check in code is optional.
- Change the schema only with an EF Core migration. Never edit a migration that is already committed.

## Security and errors

- Every endpoint requires authentication unless it is explicitly public.
- Check the role, and also whether this user may access this record.
- Return errors as problem details, with the status codes from `TASK.md` section 7. Never expose stack traces or SQL.
- Never log passwords, tokens or medical text.

## Style

- Keep nullable reference types on, and fix warnings instead of suppressing them.
- Use file-scoped namespaces and one public type per file.
