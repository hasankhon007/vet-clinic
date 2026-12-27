---
paths:
  - "frontend/src/**/*.ts"
  - "frontend/src/**/*.tsx"
  - "frontend/src/**/*.css"
---

# UI

- Group files by feature, such as `owners` or `appointments`. Keep only truly shared code in a shared folder.
- Keep TypeScript strict. Do not use `any` or silence errors with type assertions.
- Load and change server data through TanStack Query. Do not copy it into other state.
- Send all requests through one shared API client that adds the token and reads problem details.
- The backend calculates totals, balances and allowed actions. Display them and never recalculate them.
- Hide actions a role cannot use, but still handle a 401, 403 or 409 from the API.
- Every screen that loads data has loading, empty and error states.
- Show the server's validation messages next to the field they belong to where possible.
- Ask for confirmation before deleting, cancelling or deactivating, and before closing an appointment or recording a payment. Collect a reason where `TASK.md` requires one.
- Use semantic HTML, give every input a label, and keep everything usable by keyboard.
- Style with Tailwind CSS classes. Do not add a component library unless the plan calls for one.
