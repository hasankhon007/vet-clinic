---
paths:
  - "backend/tests/**"
  - "frontend/src/**/*.test.ts"
  - "frontend/src/**/*.test.tsx"
---

# Tests

- Test behaviour that someone can observe, not private methods or implementation details.
- Name each test after the situation and the expected result.
- Cover the success case, every guard or validation failure, and the boundary values.
- Where a test proves a requirement, name the ID, such as `BR-11` or `AC-7`, in the test name or a short comment.
- Keep tests independent: each creates its own data and passes in any order.
- Control time through the injected clock. Do not use sleeps or the real current date.

## Backend

- Unit tests cover Domain and Application without a database or HTTP.
- Integration tests call the real API against PostgreSQL in Testcontainers. Do not use the EF Core in-memory provider or SQLite.
- For every protected endpoint, test the allowed role and an anonymous request. Test a forbidden role only where the endpoint restricts roles.
- After a rejected change, assert that the stored data did not change.

## Frontend

- Use React Testing Library. Find elements by role or label, as a user would.
- Fake the network, not the project's own components or hooks.
