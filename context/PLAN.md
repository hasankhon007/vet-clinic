# Implementation Plan: Veterinary Clinic

Created: 2026-12-22. Last revised: 2026-12-27.

## Overview
The finished plan delivers a web application for one clinic: role-based sign-in, owners, pets, employees and a price list, appointment booking with a controlled lifecycle and audit log, medical records, prescriptions, payments, pet history and a read-only view for pet owners. It consists of 21 increments, mostly vertical slices (API, UI and tests together), split into API and UI increments where one would be too large.

## Current state (before increment 1)
- `backend/VetClinic.slnx` with four projects (`Domain`, `Application`, `Infrastructure`, `WebApi`) targeting .NET 10, with references already set up. `global.json` pins SDK 10.0.100 (`latestFeature`).
- `WebApi/Program.cs` only maps a health check at `/api/health`. The API runs on `http://localhost:5080`. The other three projects contain no source files.
- `frontend` has React 19, TypeScript, Vite 8 and oxlint. `App.tsx` shows the API status. `vite.config.ts` proxies `/api`.
- There are no test projects, no frontend test runner, no Tailwind, no TanStack Query, no database, no Docker Compose file and no authentication.

## Architecture decisions

| Decision | Reason |
|----------|--------|
| Test projects are `backend/tests/VetClinic.Domain.Tests` (xUnit, no I/O) and `backend/tests/VetClinic.IntegrationTests` (xUnit, `WebApplicationFactory`, Testcontainers PostgreSQL). | Required tooling; keeps fast tests apart from tests that need Docker. |
| Application holds one handler or service class per use case and depends on an EF-free abstraction implemented in Infrastructure. No mediator or mapping library. | Keeps the layer rules with the least machinery. |
| The state machine is one component in `Domain`. It takes current status, target status, actor (role and employee ID), assigned veterinarian, reason and guard facts (diagnosis filled, line item count, prescription count, balance) and returns a typed result. | BR-1. It can be completed and tested before the data behind the guards exists. |
| One transition endpoint: `POST /api/appointments/{id}/transitions` with `{ "to", "reason" }`. | Each (from, to) pair is one edge, so all pairs can be tested (AC-4). |
| Transition failures map as follows, checked in this order: unlisted edge 409, wrong actor 403, missing reason 400, failed data guard 409. | AC-4, AC-5, AC-6. |
| The API returns the transitions available to the current user, computed by the state machine. The UI renders buttons from that list. | BR-1: the frontend must not repeat transition rules. |
| Every command that changes an appointment or its child rows runs in one transaction that first locks the appointment row (`SELECT ... FOR UPDATE`). | Stops concurrent payments, line item changes and transitions from breaking BR-8, BR-11 and BR-12. |
| Overlap (BR-4) is enforced by a PostgreSQL exclusion constraint (`btree_gist`) on veterinarian and `tstzrange(start_time, end_time, '[)')` where status is not `Cancelled`. `end_time` is a stored column. Violations map to 409. | AC-9 requires safety under simultaneous requests. An application-only check is not enough. |
| Audit entries are written in the same transaction as the change. `AppDbContext` rejects updates and deletes of them, and a database trigger does the same. | BR-2, BR-3. |
| Users are one table with email, password hash (`PasswordHasher<T>`) and one role: `Administrator`, `Veterinarian`, `PetOwner`. JWT access tokens only. | Three fixed roles; no need for the full Identity framework. |
| Every authenticated request checks the account in the database and returns 401 if it may no longer be used (deactivated employee, soft-deleted owner). | A JWT stays valid until it expires, but BR-20 and AC-14 require existing tokens to stop working. |
| Every endpoint declares its allowed roles; a fallback policy requires authentication. `PetOwner` is refused (403) on every business endpoint until increment 19 opens specific reads. Writes are always refused for `PetOwner`. | BR-18; owner access is never granted by accident. |
| Money is `decimal` in C# and `numeric(12,2)` in PostgreSQL. Line item quantity is also `decimal` with two places. Money or quantity input with more than two decimal places is rejected. Each line amount is rounded half up (`MidpointRounding.AwayFromZero`) to two places before summing. No currency field. | BR-10. |
| Times are `DateTimeOffset` in UTC (`timestamptz`). Current time comes from `TimeProvider`. One configured clinic time zone (`Asia/Tashkent` by default) defines calendar dates; the UI shows and accepts times in that zone, not in browser local time (A16). | UTC storage is required; tests need a controllable clock; a date must mean the same day for every user. |
| Secrets (database password, JWT signing key, seed password) come from environment variables. `.env.example` lists the names with no real values. Migrations and seed data run at startup in Development only. | Technology constraints and AC-1. |
| Frontend uses React Router, TanStack Query, Tailwind CSS and a small typed `fetch` client that attaches the token and parses `application/problem+json`. Code is grouped by feature under `frontend/src/features/`. | Required stack; one place for auth and errors. |

## Assumptions

| ID | Assumption | Reason | Affects |
|----|------------|--------|---------|
| A1 | An owner's login is optional. The administrator creates it for an existing owner and sets the initial password. The administrator also creates a login for every employee. There is no password change or reset. | Both entities have a linked account and self-registration is out of scope. `TASK.md` does not say how accounts are created. Owner logins: decided by the user. | 4, 5 |
| A2 | An employee's role does not change after creation. A deactivated employee cannot be reactivated. | `TASK.md` asks for neither a role change nor reactivation. | 4, 20 |
| A3 | A missing reason returns 400 for every edge that needs one. A failed data guard (T3, T4, R2) returns 409. A wrong role or a veterinarian who is not assigned gets 403. | AC-5 and AC-6 fix only some of these codes. | 8, 11 |
| A4 | Booking an appointment writes an audit entry (old value empty, new value `Scheduled`). Rescheduling, medical field edits and prescription changes are not audited. | BR-2 lists status changes, line item changes and payments only. | 11, 14, 16 |
| A5 | The audit log is read per appointment, on the appointment page, by administrators only. | Every `AuditEntry` belongs to an appointment. | 11, 12 |
| A6 | The past-time rule also applies when rescheduling. On an update it applies when the start is changed. While `Scheduled` the administrator can change start, duration, veterinarian and complaint, but not the pet. | BR-5 names time, duration and veterinarian. | 9, 10 |
| A7 | Phone numbers must be entered with a leading `+`. Spaces, dashes and brackets are stripped, leaving 8 to 15 digits. No default country code. | BR-13 requires international format but names no country. | 5 |
| A8 | Name search is partial and case-insensitive. Phone and chip number search match the whole normalised value. | AC-10 asks for partial matching of names only. | 5, 6 |
| A10 | The line item performer is the assigned veterinarian, set by the backend. A medication line item uses the sale price. | Only the assigned veterinarian may change line items (BR-6). | 15 |
| A11 | Prescriptions are independent of line items and do not affect the total. | BR-8 counts line items only. | 16, 17 |
| A12 | Service code and medication SKU are unique. Catalogue items can be reactivated. Deactivation does not affect items already on appointments, whose quantity can still be changed. | BR-17 only forbids adding inactive items. | 7, 15 |
| A13 | A payment over the balance or outside `Ready` returns 409; an amount of zero or less returns 400. The payment date is the server time. | BR-11 and AC-7 say "rejected" without a code. | 17 |
| A14 | Pet owners see the medical fields, line items, prescriptions and payments of their pets, but not the audit log. They cannot see a soft-deleted pet or its appointments, prescriptions and payments; staff still can. A soft-deleted owner cannot sign in. | User flow 6 says they see "the same history"; BR-15 keeps deleted records readable by staff only. Deleted pet records: decided by the user. | 13, 19 |
| A15 | Complaint is not a "medical field" in BR-6. Medical fields are weight, anamnesis, examination notes and diagnosis. | The complaint is entered by the administrator at booking. | 9, 14 |
| A16 | The appointment date range filter includes both the start and the end date. Dates are calendar days in one configured clinic time zone, `Asia/Tashkent` by default, and an appointment belongs to the day on which it starts. | `TASK.md` defines neither the bounds nor the time zone. Bounds and zone: decided by the user. | 10 |
| A17 | Editing an employee changes full name and specialization only. The login email cannot be changed. | `TASK.md` does not say which fields are editable, and there is no account management beyond creation. | 4 |
| A18 | A pet cannot be moved to another owner. | `TASK.md` does not ask for ownership transfer. | 6, 13 |
| A19 | Staff can still get a soft-deleted owner or pet by ID. Writes that target a deleted record or attach something to it return 409. | BR-15 keeps history readable by staff but says nothing about writes. 409 is the code for a conflict. | 13 |
| A20 | Updating a prescription cannot change its medication. | Simplest way to keep BR-17 on updates. | 16 |

## Risks

| Risk | Mitigation | Increment |
|------|------------|-----------|
| Integration tests need a running Docker daemon. | State it in the README prerequisites; share one container per test run. | 1 |
| Transition guards are built before line items, prescriptions and payments exist, so guard facts could be left at zero. | One method builds the guard facts. Increments 15, 16 and 17 extend it and each has an HTTP test of the guard. | 11, 15, 16, 17 |
| Two simultaneous bookings both pass an application-level check. | Database exclusion constraint and a parallel-request test. | 9 |
| A pet is deleted while it is being booked. | Booking and deletion lock the same pet row. | 13 |
| A veterinarian is deactivated while being booked, or the last two administrators are deactivated at once. | Booking, rescheduling and deactivation lock the employee row; deactivating an administrator locks all active administrator rows. | 9, 20 |
| New endpoints are added without authorization. | A test enumerates all endpoints and fails if one other than health and login has no role policy. | 2 |
| The skeleton uses very new tool versions (TypeScript 7, Vite 8); test and styling packages may not all accept them. | Add and verify the whole frontend toolchain in one increment before feature UI. | 3 |

## Increment summary

| # | Title | Depends on | Status |
|---|-------|------------|--------|
| 1 | Backend foundation: database, errors, test projects | none | completed |
| 2 | Sign-in API, roles and seeded accounts | 1 | completed |
| 3 | Frontend foundation and sign-in screen | 2 | completed |
| 4 | Employee management | 3 | completed |
| 5 | Owner management and search | 3 | completed |
| 6 | Pet management and search | 5 | completed |
| 7 | Price list: services and medications | 3 | completed |
| 8 | Appointment state machine | 1 | completed |
| 9 | Booking and scheduling API | 4, 6, 8 | completed |
| 10 | Appointments table and booking screens | 9 | completed |
| 11 | Transition API and audit log | 9 | completed |
| 12 | Appointment page: status actions and audit view | 10, 11 | completed |
| 13 | Soft delete of owners and pets | 10 | completed |
| 14 | Medical record fields | 12 | completed |
| 15 | Line items and total | 7, 14 | completed |
| 16 | Prescriptions | 7, 14 | completed |
| 17 | Payments, balance and closing | 15 | completed |
| 18 | Pet card history | 13, 15 | completed |
| 19 | Pet owner read API | 13, 16, 17, 18 | completed |
| 20 | Employee deactivation | 4, 9 | completed |
| 21 | Pet owner screens and release check | 19, 20 | completed |

## Increments

### Increment 1: Backend foundation: database, errors, test projects
- **Status:** completed
- **Depends on:** none
- **Covers:** AC-1 (setup)

**Goal:** The API connects to PostgreSQL, returns errors as problem details and has unit and integration test projects that pass.

**In scope:**
- `compose.yaml` for PostgreSQL, `.env.example`, connection string from environment variables.
- EF Core with Npgsql in Infrastructure, `AppDbContext`, an empty initial migration, `dotnet-ef` in a local tool manifest, apply migrations at startup in Development.
- `application/problem+json` handling for 400, 401, 403, 404 and 409, with Application-level exception or result types for validation, not found, forbidden and conflict.
- Health check that includes the database.
- The two test projects, added to the solution, with a shared Testcontainers fixture.
- README: prerequisites (Docker), environment variables, run and test commands.
- Local configuration: the developer copies `.env.example` to `.env` (already ignored by git). Docker Compose reads it, but `dotnet run` does not, so the README tells the developer to export it in the same shell first (`set -a; source .env; set +a`). Values containing spaces or semicolons, such as the connection string, are quoted in `.env.example`.

**Not in this increment:** users and JWT (2), frontend tooling (3), domain entities.

**Expected changes:** `compose.yaml`, `.env.example`, `.config/`, `backend/VetClinic.slnx`, `backend/src/VetClinic.Infrastructure`, `backend/src/VetClinic.Application`, `backend/src/VetClinic.WebApi`, `backend/tests/`, `README.md`.

**Provides for later increments:** `AppDbContext`, error types and their HTTP mapping, integration test fixture (API client on a real database).

**Completion criteria:**
- [x] `dotnet build backend/VetClinic.slnx` succeeds.
- [x] `dotnet test backend/VetClinic.slnx` passes, including an integration test that gets 200 from `/api/health` against a migrated Testcontainers database and a test that an unhandled conflict error returns 409 as `application/problem+json`.
- [x] After copying `.env.example` to `.env`, filling in the values, and running `set -a; source .env; set +a`, `docker compose up -d` and `dotnet run --project backend/src/VetClinic.WebApi` as the README describes, `curl http://localhost:5080/api/health` returns `Healthy`; with the database stopped it does not.
- [x] `git grep` finds no password or key value in tracked files.

### Increment 2: Sign-in API, roles and seeded accounts
- **Status:** completed
- **Depends on:** 1
- **Covers:** AC-2, AC-14, BR-18, BR-20

**Goal:** A seeded user of each role can obtain a JWT, the API enforces authentication and roles, and a deactivated employee is locked out.

**In scope:**
- `User` (email, password hash, role) and `Employee` (full name, role, specialization for veterinarians only, linked user, active flag, true by default) with a migration.
- `POST /api/auth/login`, `GET /api/auth/me`.
- Sign-in fails with 401 for a deactivated employee. Every authenticated request checks that the linked employee is still active, so tokens issued before deactivation return 401.
- JWT validation, role policies, fallback policy requiring authentication.
- Development seed: one administrator, one veterinarian (with employee records) and one pet owner user. Emails documented in the README, password from an environment variable.
- A test that enumerates all mapped endpoints and fails if any except health and login has no role requirement (`/api/auth/me` allows all three roles).

**Not in this increment:** sign-in screen (3), employee management (4), the deactivation action (20), the owner record for the seeded pet owner (5).

**Expected changes:** `Domain`, `Application`, `Infrastructure` (configuration, migration, seeder), `WebApi`, `backend/tests`, `.env.example`, `README.md`.

**Provides for later increments:** current-user abstraction (user ID, role, employee ID), role policies, the employee active flag, the per-request account check, integration test helpers that sign in as each role.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: each of the three seeded accounts logs in and `/api/auth/me` returns its role; a wrong password returns 401; a request without a token returns 401; a test endpoint or policy check refuses a wrong role with 403.
- [x] The endpoint enumeration test passes.
- [x] A test signs in as an employee, sets the active flag to false directly in the database, and shows that the existing token returns 401 and a new sign-in returns 401.
- [x] Starting the API twice does not duplicate seed data.

### Increment 3: Frontend foundation and sign-in screen
- **Status:** completed
- **Depends on:** 2
- **Covers:** AC-1, AC-2

**Goal:** A user signs in through the UI and sees a layout for their role. The frontend test toolchain works.

**In scope:**
- Tailwind CSS, TanStack Query, React Router, Vitest and React Testing Library; `test` script that runs once and exits.
- Typed API client (token, problem details, 401 returns to sign-in).
- Sign-in page, sign-out, protected routes, navigation per role with placeholder pages. The API status check may move but stays visible on the sign-in page.
- README: frontend test command.

**Not in this increment:** feature pages (4 onwards).

**Expected changes:** `frontend/package.json`, `frontend/vite.config.ts`, `frontend/src/`, `README.md`.

**Provides for later increments:** API client, app layout, role-aware routing, form and error display components, test utilities.

**Completion criteria:**
- [x] `npm --prefix frontend run build`, `npm --prefix frontend run lint` and `npm --prefix frontend test` succeed.
- [x] Tests show: successful sign-in opens the role's layout; a 401 shows an error message; a protected route without a token shows sign-in.
- [x] With the API running, each seeded account signs in at `http://localhost:5173` and sees its own navigation.

### Increment 4: Employee management
- **Status:** completed
- **Depends on:** 3
- **Covers:** BR-18

**Goal:** An administrator lists, creates and edits employees and their login accounts.

**In scope:**
- API: list, get, create (with email and initial password), update. Specialization accepted only for veterinarians. Duplicate email returns 409. Administrator only, plus a staff-readable list of veterinarians (ID, name and active flag) for booking and filtering. Update changes full name and specialization only, not the login email, password, role or active flag (A17). No delete endpoint.
- UI: employee list (showing who is active) and form.

**Not in this increment:** deactivating employees (20); working hours and pay (out of scope).

**Expected changes:** `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/employees`, tests.

**Provides for later increments:** `GET /api/veterinarians`.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: a created veterinarian can sign in; specialization on an administrator returns 400; duplicate email returns 409; veterinarian and pet owner get 403 on management endpoints.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: an update of a veterinarian's full name and specialization is returned by a following get; an update that gives an administrator a specialization returns 400; role, login email and active flag are unchanged after an update.
- [x] `npm --prefix frontend test` passes with a test of the employee form including a server validation error.
- [x] An administrator creates a veterinarian in the UI and it appears in the list.

### Increment 5: Owner management and search
- **Status:** completed
- **Depends on:** 3
- **Covers:** BR-13, BR-18, AC-10

**Goal:** An administrator finds owners by name or phone and creates and edits them.

**In scope:**
- `Owner` (full name, phone, email optional, linked user optional, `deletedAt`) with a migration. Phone normalisation in Domain (A7). Partial unique index on phone for active owners, and an index on phone.
- API: search and list, get, create, update. Writes: administrator. Reads: administrator and veterinarian.
- API: the administrator creates a login for an existing owner (login email and initial password, role `PetOwner`), linked to the owner (A1). An email already used by any user returns 409; an owner who already has a login returns 409.
- Seed the owner record for the seeded pet owner user.
- UI: owner search, detail and form, and a create-login action on the detail page of an owner without a login. Veterinarians see them read-only.

**Not in this increment:** pets (6), deletion (13), owner self-access (19).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/owners`, tests.

**Provides for later increments:** `Owner` entity and endpoints, soft-delete column.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: a phone with spaces and dashes is stored as `+` and digits; a missing or invalid phone returns 400; a duplicate phone among active owners returns 409 and the same phone is allowed when the other owner has `deletedAt` set; search finds an owner by part of the name in another letter case and by phone; a veterinarian gets 403 on writes; a pet owner gets 403.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: an update of an owner's name, phone and email is returned by a following get; changing the phone to another active owner's phone returns 409; saving an owner with their own unchanged phone succeeds.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: after the administrator creates a login for an existing owner, that email and initial password sign in and `/api/auth/me` returns `PetOwner`; a duplicate email returns 409; a second login for the same owner returns 409; a veterinarian gets 403.
- [x] `npm --prefix frontend test` passes with tests of search, the owner form and the create-login form including a duplicate email error.
- [x] In the UI an administrator searches a phone, gets no match and creates the owner.

### Increment 6: Pet management and search
- **Status:** completed
- **Depends on:** 5
- **Covers:** BR-14, BR-18, AC-10

**Goal:** An administrator adds pets to owners, and staff find pets by name or chip number.

**In scope:**
- `Pet` (owner, name, species dog/cat/other, breed, sex, date of birth, coloring, chip number optional, `deletedAt`) with a migration. Partial unique index on chip number for active pets; indexes on chip number and pet name (`pg_trgm`).
- API: search and list, get, create, update (a pet's owner cannot be changed, A18). Writes: administrator. Reads: staff.
- UI: pets on the owner page, pet search, pet page with basic data, pet form. This completes user flow 1.

**Not in this increment:** appointment history and vaccinations on the pet page (18), deletion (13).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/pets`, tests.

**Provides for later increments:** `Pet` entity, pet search endpoint, pet page.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: duplicate chip number among active pets returns 409; two pets without chip numbers are allowed; a chip number of a pet with `deletedAt` set can be reused; search finds a pet by partial name ignoring case and by chip number; veterinarian writes and all pet owner calls return 403.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: an update of a pet's fields is returned by a following get; changing the chip number to another active pet's chip number returns 409; saving a pet with its own unchanged chip number succeeds.
- [x] `npm --prefix frontend test` passes with tests of pet search and the pet form.
- [x] In the UI an administrator adds a pet to an owner and finds it by part of its name.

### Increment 7: Price list: services and medications
- **Status:** completed
- **Depends on:** 3
- **Covers:** BR-10, BR-17, BR-18

**Goal:** An administrator maintains services and medications and deactivates them instead of deleting.

**In scope:**
- `Service` (code, name, category examination/vaccination/diagnostics/surgery/other, duration, price, active) and `Medication` (SKU, name, dosage form, purchase price, sale price, active) with a migration. Prices are two-decimal and not negative.
- API: list (with an active filter), get, create, update, activate and deactivate. No delete endpoints. Writes: administrator. Reads: staff.
- UI: two price list pages.

**Not in this increment:** rejecting inactive items on appointments (15, 16); stock levels (out of scope).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/catalog`, tests.

**Provides for later increments:** `Service`, `Medication`, active-only list endpoints.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: duplicate code or SKU returns 409; a price with three decimals or below zero returns 400; a deactivated item is missing from the active-only list and still readable by ID; no `DELETE` route exists; veterinarian writes return 403.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing, for both services and medications: an update is returned by a following get; changing the code or SKU to one already in use returns 409; saving an item with its own unchanged code or SKU succeeds; a reactivated item is back in the active-only list.
- [x] `npm --prefix frontend test` passes with a test of a price list form, deactivation and reactivation.

### Increment 8: Appointment state machine
- **Status:** completed
- **Depends on:** 1
- **Covers:** BR-1, AC-4, T1, T2, T3, T4, T5, T6, T7, T8, T9, R1, R2, R3, R4

**Goal:** One Domain component holds every transition rule from section 5 of `TASK.md`, fully unit tested.

**In scope:**
- `AppointmentStatus` with the eight statuses.
- State machine as described in Architecture decisions: the 13 edges, permitted actor per edge (assigned veterinarian or administrator), reason requirement, data guards of T3, T4 and R2, typed results (not listed, forbidden, reason required, guard failed, allowed), and a query for the edges available to an actor.
- A blank or whitespace reason or diagnosis counts as missing.

**Not in this increment:** the `Appointment` entity (9), HTTP endpoint and audit (11).

**Expected changes:** `backend/src/VetClinic.Domain`, `backend/tests/VetClinic.Domain.Tests`.

**Provides for later increments:** `AppointmentStatus`, the state machine, its guard facts and result types.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with a success test for each of the 13 edges.
- [x] Each guard has a failing test: wrong actor for every edge; missing reason for T6, T8, T9, R1, R2, R3, R4; T3 without diagnosis and without line items; T4 with non-zero balance; R2 with a line item and with a prescription.
- [x] A theory over all 64 (from, to) pairs confirms that exactly the 13 listed ones are accepted and the other 51 give "not listed", including every transition out of `Closed` and `Cancelled`.
- [x] `VetClinic.Domain.csproj` still has no package or project references.

### Increment 9: Booking and scheduling API
- **Status:** completed
- **Depends on:** 4, 6, 8
- **Covers:** BR-4, BR-5, BR-18, BR-20, AC-9

**Goal:** An administrator books and reschedules appointments through the API without overlaps.

**In scope:**
- `Appointment` with all fields of section 3 (medical fields empty until increment 14; responsible administrator is the user who books), `end_time`, status stored as text, exclusion constraint, migration.
- API: create (default duration 30 minutes, status `Scheduled`), get by ID, update start, duration, veterinarian and complaint while `Scheduled` only (A6).
- Validation: not in the past, positive duration, the assignee is a veterinarian, the pet is active.
- A deactivated veterinarian cannot be assigned, on create or on reschedule (409). This includes rescheduling that leaves the veterinarian unchanged. Both operations lock the veterinarian's employee row.
- Writes: administrator. Reads: staff.

**Not in this increment:** list, filters and UI (10), status changes and audit (11).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, tests.

**Provides for later increments:** `Appointment` entity and endpoints, the row-locking pattern, test helper that creates an appointment in any status.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: overlap returns 409 for create and reschedule; a booking starting exactly when another ends succeeds; a `Cancelled` appointment does not block its slot; a past start returns 400; omitted duration gives 30 minutes; changing time, duration or veterinarian outside `Scheduled` returns 409; veterinarian writes return 403.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing, for create and for reschedule: a zero or negative duration returns 400; an assignee who is not a veterinarian returns 400. A reschedule that moves the start into the past returns 400. Each rejected reschedule leaves the appointment unchanged.
- [x] Tests set a veterinarian's active flag to false directly in the database and show that create and reschedule to that veterinarian return 409.
- [x] A test sends two parallel requests for the same slot: exactly one returns 201, the other 409, and one row exists.

### Increment 10: Appointments table and booking screens
- **Status:** completed
- **Depends on:** 9
- **Covers:** AC-11, BR-5, BR-18, BR-21

**Goal:** Staff browse appointments with filters, and an administrator books and reschedules in the UI.

**In scope:**
- API: `GET /api/appointments` filtered by status, date range, veterinarian and pet, combined, sorted by start time and paginated (page, page size with a maximum, total count).
- Date range (A16): the API takes `from` and `to` as calendar dates (`yyyy-MM-dd`), both inclusive, and matches start times from 00:00 on `from` up to, but not including, 00:00 on the day after `to`, in the clinic time zone, converted to UTC. `from` after `to` returns 400.
- Clinic time zone setting (`Clinic__TimeZone`, default `Asia/Tashkent`), returned by `/api/auth/me`. A shared frontend formatter shows and reads all times in that zone.
- Pet date of birth (BR-21): creating or updating a pet with a date of birth later than today in the clinic time zone returns 400.
- UI: appointments table with the four filters and paging; booking form (pet search, active veterinarians only, start, duration defaulting to 30, complaint); reschedule form for `Scheduled`; a basic read-only appointment page.
- Veterinarians see the table and page without booking controls.

**Not in this increment:** status buttons and audit view (12), calendar views and working hours (not required or out of scope).

**Expected changes:** `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/appointments`, shared frontend code, `.env.example`, `README.md`, tests.

**Provides for later increments:** appointment list endpoint and table, appointment page shell, the clinic time zone formatter used wherever times are shown.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests for each filter, a combined filter, page boundaries and total count.
- [x] Date range tests with the default zone show: appointments starting at 00:00 on `from` and 23:59 on `to` (Tashkent time) are returned; those at 23:59 the day before `from` and 00:00 the day after `to` are not; `from` equal to `to` returns that day.
- [x] A frontend test run with a browser time zone other than `Asia/Tashkent` shows and submits times in the clinic zone.
- [x] `npm --prefix frontend test` passes with tests that filters change the request, paging works and a 409 overlap message is shown on the booking form.
- [x] `npm --prefix frontend test` passes with tests of the reschedule form: it is filled with the current start, duration, veterinarian and complaint, submits the changed values, shows a 409 overlap message and is not offered for an appointment that is not `Scheduled`.
- [x] In the UI an administrator books an appointment and finds it by filtering on the pet.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: creating or updating a pet with a future date of birth returns 400; today's date in the clinic time zone is accepted.

### Increment 11: Transition API and audit log
- **Status:** completed
- **Depends on:** 9
- **Covers:** BR-1, BR-2, BR-3, BR-18, AC-4, AC-6, T1, T2, T3, T4, T5, T6, T7, T8, T9, R1, R2, R3, R4

**Goal:** Statuses change only through the state machine, and every change is recorded in an audit log that cannot be altered.

**In scope:**
- `POST /api/appointments/{id}/transitions`, using the increment 8 component and the error mapping in Architecture decisions.
- One method that builds the guard facts from stored data. Diagnosis comes from the appointment; line items, prescriptions and payments do not exist yet, so their counts and the balance are zero.
- `AuditEntry` (appointment, user, time, action, old value, new value, reason), migration with the no-update, no-delete trigger, and the `AppDbContext` guard.
- Audit entry for every transition, and for booking (A4).
- `GET /api/appointments/{id}/audit` for administrators.
- Available transitions for the current user in the appointment response.

**Not in this increment:** UI (12); line item audit and guard data (15); prescription guard data (16); payment audit and balance (17).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, tests.

**Provides for later increments:** audit writer for line items and payments, guard facts method, available transitions in the response.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with an HTTP success test for each edge except T3 (starting status set up directly in the database) that also checks the audit entry's user, time, old value, new value and reason. T3 cannot succeed yet because line items do not exist: a test shows it returns 409, and increment 15 adds its success test.
- [x] An HTTP test over all pairs of statuses returns 409 for every unlisted pair and leaves the status unchanged.
- [x] Tests show: veterinarian rollback returns 403; administrator rollback without a reason returns 400; with a reason it succeeds and appears in the audit endpoint; an unassigned veterinarian gets 403 on T2; pet owner gets 403; veterinarian gets 403 on the audit endpoint.
- [x] Tests show that updating or deleting an audit entry fails both through `AppDbContext` and through raw SQL, and no API route changes audit entries.

### Increment 12: Appointment page: status actions and audit view
- **Status:** completed
- **Depends on:** 10, 11
- **Covers:** BR-1, AC-6, T1, T2, T3, T4, T5, T6, T7, T8, T9, R1, R2, R3, R4

**Goal:** Staff move appointments through the lifecycle in the UI, and administrators read the audit log.

**In scope:**
- Buttons built from the available transitions returned by the API, a reason dialog where required, guard failure messages from problem details, refresh of page and table after a change.
- Audit log section for administrators.

**Not in this increment:** medical fields (14), line items (15), prescriptions (16), payments (17).

**Expected changes:** `frontend/src/features/appointments`, tests.

**Provides for later increments:** appointment page sections and transition controls.

**Completion criteria:**
- [x] `npm --prefix frontend test` passes with tests showing: only the returned transitions are rendered; a rollback cannot be submitted without a reason; a 409 is displayed and the status shown is unchanged; the audit section is absent for a veterinarian.
- [x] In the UI: administrator checks in (T1), veterinarian starts (T2), holds with a reason (T6) and resumes (T7), and the administrator sees those entries in the audit log.

### Increment 13: Soft delete of owners and pets
- **Status:** completed
- **Depends on:** 10
- **Covers:** BR-15, BR-16, BR-18, AC-13

**Goal:** An administrator deletes owners and pets without losing appointment history.

**In scope:**
- `DELETE` for pets and owners that sets `deletedAt`. Refused with 409 if any related appointment is not `Closed` or `Cancelled`. Deleting an owner also soft-deletes their pets in one transaction.
- Deleted records are excluded from lists, search and pickers. Past appointments still show the pet and owner to staff.
- Direct calls (A19): staff can still get a deleted owner or pet by ID, marked as deleted. Writes that target a deleted record or attach something to it return 409: updating or deleting it again, creating a login or a pet for a deleted owner, and booking a deleted pet.
- A deleted owner's user account cannot sign in or use an existing token.
- Deletion and booking lock the pet row. Pet creation and owner deletion lock the owner row, so no active pet can end up under a deleted owner.
- UI: delete actions with confirmation for administrators.

**Not in this increment:** restoring records (out of scope), pet card history (18).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/owners`, `frontend/src/features/pets`, tests.

**Provides for later increments:** consistent soft-delete filtering that appointment history queries bypass.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: deletion returns 409 for an owner or pet with an appointment in each non-terminal status; succeeds with only `Closed` and `Cancelled` ones; owner deletion sets `deletedAt` on all their pets; deleted records are missing from list and search; staff get 200 for their past appointments; booking a deleted pet returns 409; a deleted owner cannot sign in; a token issued to an owner before deletion returns 401; veterinarians get 403.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: staff get 200 for a deleted owner and a deleted pet by ID; updating or deleting a deleted owner or pet returns 409; creating a pet or a login for a deleted owner returns 409 and creates nothing.
- [x] `npm --prefix frontend test` passes with a test of the delete confirmation and the 409 message.

### Increment 14: Medical record fields
- **Status:** completed
- **Depends on:** 12
- **Covers:** BR-6, BR-18

**Goal:** The assigned veterinarian records weight, anamnesis, examination notes and diagnosis while the appointment is `InProgress`.

**In scope:**
- API: update of the four medical fields. Allowed only in `InProgress` (else 409) and only for the assigned veterinarian (else 403). Weight is positive when given.
- UI: medical record form on the appointment page, read-only otherwise.

**Not in this increment:** line items (15), prescriptions (16), weight history (18).

**Expected changes:** `Domain`, `Application`, `WebApi`, `frontend/src/features/appointments`, tests.

**Provides for later increments:** the Domain check "may edit medical record" reused by line items and prescriptions.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: save succeeds for the assigned veterinarian in `InProgress`; returns 409 in each other status; returns 403 for another veterinarian and for an administrator; after saving a diagnosis, T3 fails only because there is no line item.
- [x] `npm --prefix frontend test` passes with tests of editable and read-only states.

### Increment 15: Line items and total
- **Status:** completed
- **Depends on:** 7, 14
- **Covers:** BR-2, BR-6, BR-8, BR-9, BR-10, BR-17, BR-18, AC-4, AC-7, AC-8, T3, R2

**Goal:** The veterinarian adds services and medications to an appointment, and the backend calculates the total.

**In scope:**
- `LineItem` (appointment, service or medication, quantity, unit price, performer) with a migration and a check that exactly one of service or medication is set.
- API: add, change quantity, remove, under the BR-6 check. Name copied from the service or medication and unit price from service price or medication sale price; performer per A10; inactive items rejected (409).
- Quantity is a decimal with up to two places (`numeric(12,2)`), greater than zero. Zero, negative and three-decimal values return 400.
- Each line amount (quantity x unit price) is rounded half up (away from zero) to two places in Domain; the total is the sum of the rounded amounts, calculated by the backend and returned with the appointment.
- Audit entry for every add, change and removal.
- Guard facts include the line item count (T3, R2).
- UI: line item section with pickers of active items and the total.

**Not in this increment:** balance, payments and BR-12 (17); prescriptions (16).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/appointments`, tests.

**Provides for later increments:** `LineItem`, total calculation in Domain.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: 1 x 150.00 and 2 x 25.50 give a total of 201.00; changing the price list afterwards leaves unit price and total unchanged; adding an inactive service or medication returns 409; quantity 0, -1 and 1.005 return 400; quantity 1.50 at 10.00 gives a line amount of 15.00; 0.50 x 0.25 gives 0.13; two such lines give a total of 0.26 (rounded per line, not on the sum); changes outside `InProgress` return 409 and by others than the assigned veterinarian 403; each change creates an audit entry with old and new values.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: a medication whose purchase and sale prices differ is added with the sale price as unit price; the performer of an added service and medication line item is the assigned veterinarian.
- [x] HTTP tests show T3 succeeds with a diagnosis and one line item (and writes its audit entry), and R2 returns 409 while a line item exists.
- [x] `npm --prefix frontend test` passes with a test of adding an item with a fractional quantity, removing it and showing the server total.

### Increment 16: Prescriptions
- **Status:** completed
- **Depends on:** 7, 14
- **Covers:** BR-6, BR-17, BR-18, BR-22, AC-4, R2

**Goal:** The assigned veterinarian records prescriptions during an appointment.

**In scope:**
- `Prescription` (appointment, medication, dosage, frequency, course duration in days above zero) with a migration.
- API: add, update, remove under the BR-6 check; inactive medications cannot be added (409).
- The medication name and dosage form are copied to the prescription when it is added (BR-22). A migration fills them for existing prescriptions.
- Update changes dosage, frequency and course duration only. The medication cannot be changed; to switch, remove the prescription and add another (A20). A prescription whose medication was deactivated later can still be updated.
- Guard facts include the prescription count (R2).
- UI: prescription section on the appointment page.

**Not in this increment:** billing of prescribed medications (A11), owner view (19, 21).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/appointments`, tests.

**Provides for later increments:** `Prescription` entity and read model.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: add, update and remove work in `InProgress` for the assigned veterinarian; 409 in other statuses; 403 for others; inactive medication returns 409; R2 returns 409 while a prescription exists and succeeds after removal.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: an update request that names another, inactive medication leaves the prescription's medication unchanged; a prescription whose medication was deactivated after it was added can still have its dosage updated.
- [x] `npm --prefix frontend test` passes with a test of the prescription form.
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: renaming a medication or changing its dosage form leaves existing prescriptions unchanged, also after they are edited; the migration fills the name and dosage form of existing prescriptions.

### Increment 17: Payments, balance and closing
- **Status:** completed
- **Depends on:** 15
- **Covers:** BR-2, BR-8, BR-10, BR-11, BR-12, BR-18, AC-3, AC-4, AC-5, AC-7, T4

**Goal:** The administrator records payments, marks the appointment paid and closes it, completing the full path in the UI.

**In scope:**
- `Payment` (appointment, amount, date, recorded by) with a migration. No edit or delete.
- API: record payment (administrator, `Ready` only, above zero, two decimals, not above balance), payments and balance returned with the appointment, audit entry per payment.
- Guard facts use the real balance (T4).
- BR-12: a line item change that would make the total lower than the amount paid returns 409.
- UI: payment list, payment form, total and balance.

**Not in this increment:** refunds, discounts, taxes, invoices (out of scope).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/appointments`, tests.

**Provides for later increments:** `Payment` entity and read model.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: for items 1 x 150.00 and 2 x 25.50, after paying 100.00 the balance is 101.00 and paying 101.01 returns 409; T4 with non-zero balance returns 409 and the status stays `Ready`; T4 with zero balance succeeds; payment in another status returns 409; amount 0 returns 400; veterinarian gets 403; each payment creates an audit entry.
- [x] A test pays, rolls back with R3 and shows that lowering the total below the paid amount returns 409 while a change keeping it at or above succeeds.
- [x] A test sends two parallel payments that together exceed the balance and only one succeeds.
- [x] `npm --prefix frontend test` passes with a test of the payment form and balance display.
- [x] In the UI one appointment is taken through `Scheduled`, `CheckedIn`, `InProgress`, `Ready`, `Paid`, `Closed` with the seeded accounts.

### Increment 18: Pet card history
- **Status:** completed
- **Depends on:** 13, 15
- **Covers:** BR-7, BR-18, AC-13

**Goal:** Staff open a pet card and see past appointments, diagnoses, weights and vaccinations.

**In scope:**
- API: pet history returning appointments (date, veterinarian, status, diagnosis), weight history from appointment weights, and vaccinations as line items whose service category is vaccination. Cancelled appointments contribute no weights or vaccinations. Works for a soft-deleted pet when requested by staff.
- UI: history sections on the pet page with links to appointments; a deleted pet's card is reachable from its past appointment and marked as deleted.

**Not in this increment:** owner access (19, 21), vaccination reminders (out of scope).

**Expected changes:** `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/pets`, tests.

**Provides for later increments:** pet history endpoint and view components.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing: only vaccination-category line items are listed as vaccinations; weight history holds the recorded weights in date order; staff get the history of a soft-deleted pet.
- [x] A test records a weight in `InProgress`, rolls back with R2, cancels with T9 and shows that the weight is not in the pet's weight history.
- [x] `npm --prefix frontend test` passes with a test rendering the three history sections and the empty state.

### Increment 19: Pet owner read API
- **Status:** completed
- **Depends on:** 13, 16, 17, 18
- **Covers:** BR-18, BR-19, AC-12

**Goal:** A signed-in pet owner reads their own data through the API and nothing else.

**In scope:**
- Open these reads to `PetOwner`, always filtered by the owner linked to the user: own profile, pets, pet history, appointments (with prescriptions) and payments.
- Another owner's record, a soft-deleted pet and a non-existent ID all return the same 404.
- A pet owner cannot see a soft-deleted pet or its appointments, prescriptions and payments (A14): they are left out of the owner's lists, and requests for them by ID return 404. Staff still see them.
- List endpoints return only own records, whatever filters are sent. Price lists, employees, audit log and all writes stay 403.
- Development seed data so access limits can be observed: a pet for the seeded pet owner with one past `Closed` appointment (assigned to the seeded veterinarian, with a diagnosis, a line item, a prescription and a matching payment), and a second owner with a pet. Seeding stays repeatable without duplicates.

**Not in this increment:** UI (21), any owner write (out of scope).

**Expected changes:** `Application`, `Infrastructure`, `WebApi`, tests.

**Provides for later increments:** owner-scoped endpoints.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with tests showing for each owner-readable resource: own record 200; another owner's record 404 with the same problem body as a random ID.
- [x] Tests show that list filters naming another owner's pet return no records, and that every write endpoint returns 403 for a pet owner.
- [x] Tests soft-delete a pet with a `Closed` appointment, prescription and payment and show: its owner gets 404 for the pet, its history and the appointment by ID, and none of its appointments, prescriptions or payments appear in the owner's lists; an administrator still gets 200 for the appointment.
- [x] A test signs in as the seeded pet owner and gets the seeded pet and its appointment with its prescription and payment; starting the API twice does not duplicate them.

### Increment 20: Employee deactivation
- **Status:** completed
- **Depends on:** 4, 9
- **Covers:** BR-18, BR-20, AC-14

**Goal:** An administrator deactivates an employee, who then loses access and receives no new appointments.

**In scope:**
- API: `POST /api/employees/{id}/deactivate`, administrator only. No delete and no reactivation (A2).
- 409 for a veterinarian with any appointment that is not `Closed` or `Cancelled`, and for the last active administrator.
- Deactivation locks the employee row (and all active administrator rows when the target is an administrator), so it cannot race with booking or another deactivation.
- UI: deactivate action with confirmation on the employee list, showing the 409 message.
- Sign-in and token rejection (increment 2) and the assignment block (increment 9) already exist; this increment tests them through the real action.

**Not in this increment:** reactivation; reassigning a veterinarian's appointments (the administrator can reschedule `Scheduled` ones through increment 9).

**Expected changes:** `Domain`, `Application`, `Infrastructure`, `WebApi`, `frontend/src/features/employees`, tests.

**Provides for later increments:** none.

**Completion criteria:**
- [x] `dotnet test backend/VetClinic.slnx` passes with a test showing: after deactivation through the API, sign-in fails and a request with the previously issued token returns 401.
- [x] Tests show: booking or rescheduling to the deactivated veterinarian returns 409; deactivating a veterinarian returns 409 with an appointment in each non-terminal status and succeeds with only `Closed` and `Cancelled` ones; deactivating the last active administrator returns 409 and succeeds when another active one exists; veterinarian and pet owner get 403; no `DELETE` employee route exists.
- [x] A test with two active administrators sends parallel requests deactivating each: at least one active administrator remains.
- [x] `npm --prefix frontend test` passes with a test of the confirmation and the 409 message.

### Increment 21: Pet owner screens and release check
- **Status:** completed
- **Depends on:** 19, 20
- **Covers:** AC-1, AC-12

**Goal:** A pet owner signs in and sees their profile, pets, history, appointments, prescriptions and payments, read-only. The finished application passes the clean-checkout check.

**In scope:**
- Owner pages reusing the history and appointment view components, with no edit controls, and a not-found page for 404.
- README brought up to date for the whole application, including how local environment variables are set.

**Not in this increment:** online booking and self-registration (out of scope).

**Expected changes:** `frontend/src/features/portal`, routing, `README.md`, tests.

**Provides for later increments:** none.

**Completion criteria:**
- [x] `npm --prefix frontend test` passes with tests showing owner pages have no edit controls and a 404 shows the not-found page.
- [x] In the UI the seeded pet owner sees their seeded pet and its appointment and does not see the second owner's pet, and opening the second owner's pet URL shows the not-found page.
- [x] On a fresh clone, following only the README (including creating `.env` from `.env.example` and exporting its variables), the backend and frontend build and all tests pass.

## Requirements coverage

| Requirement | Increments |
|-------------|------------|
| BR-1 | 8, 11, 12 |
| BR-2 | 11, 15, 17 |
| BR-3 | 11 |
| BR-4 | 9 |
| BR-5 | 9, 10 |
| BR-6 | 14, 15, 16 |
| BR-7 | 18 |
| BR-8 | 15, 17 |
| BR-9 | 15 |
| BR-10 | 7, 15, 17 |
| BR-11 | 17 |
| BR-12 | 17 |
| BR-13 | 5 |
| BR-14 | 6 |
| BR-15 | 13 |
| BR-16 | 13 |
| BR-17 | 7, 15, 16 |
| BR-18 | 2, 4, 5, 6, 7, 9, 10, 11, 13, 14, 15, 16, 17, 18, 19, 20 |
| BR-19 | 19 |
| BR-20 | 2, 9, 20 |
| BR-21 | 10 |
| BR-22 | 16 |
| AC-1 | 1, 3, 21 |
| AC-2 | 2, 3 |
| AC-3 | 17 |
| AC-4 | 8, 11, 15, 16, 17 |
| AC-5 | 17 |
| AC-6 | 11, 12 |
| AC-7 | 15, 17 |
| AC-8 | 15 |
| AC-9 | 9 |
| AC-10 | 5, 6 |
| AC-11 | 10 |
| AC-12 | 19, 21 |
| AC-13 | 13, 18 |
| AC-14 | 2, 20 |
| T1 | 8, 11, 12 |
| T2 | 8, 11, 12 |
| T3 | 8, 11, 12, 15 |
| T4 | 8, 11, 12, 17 |
| T5 | 8, 11, 12 |
| T6 | 8, 11, 12 |
| T7 | 8, 11, 12 |
| T8 | 8, 11, 12 |
| T9 | 8, 11, 12 |
| R1 | 8, 11, 12 |
| R2 | 8, 11, 12, 15, 16 |
| R3 | 8, 11, 12 |
| R4 | 8, 11, 12 |

## Revision history

| Date | Change | Reason |
|------|--------|--------|
| 2026-12-22 | Plan created | Initial version from `TASK.md` |
| 2026-12-22 | Planned employee deactivation: active flag and token rejection in 2, assignment block in 9, new increment 21; 4, A2, risks and coverage updated | F1 |
| 2026-12-22 | Removed A9; decimal quantities and half-up line rounding in increment 15 and in the money decision | F2 |
| 2026-12-22 | Owner login is created for an existing owner, with duplicate email handling and criteria in increment 5; A1 updated | F3 |
| 2026-12-22 | Added a test that a deleted owner's existing token returns 401 (increment 13) | F4 |
| 2026-12-22 | Defined inclusive date range and clinic time zone in increment 10; added A16; UI time decision changed from browser local time to clinic time | F5 |
| 2026-12-22 | Second review: added update criteria to increments 4 to 7 (with uniqueness conflicts for phone, chip number, code and SKU), a reactivation test to 7 and a reschedule form test to 10; added A17 and A18 | F1 (second review) |
| 2026-12-22 | Added criteria for zero or negative duration, non-veterinarian assignee and rescheduling into the past in increment 9; A6 clarified | F2 (second review) |
| 2026-12-22 | Added tests for medication sale price and performer (increment 15) and no weight from a cancelled appointment (increment 18) | F3 (second review) |
| 2026-12-22 | Defined direct calls on deleted records, with 409 for writes and tests, in increment 13; added A19 | F4 (second review) |
| 2026-12-22 | Prescription update cannot change the medication (increment 16); added A20 | F5 (second review) |
| 2026-12-22 | Pet owners cannot see a deleted pet or its appointments, prescriptions and payments (A14, increment 19); decided by the user | F6 (second review) |
| 2026-12-22 | Seeded a pet with a closed appointment for the seeded pet owner (increment 19); tightened the UI check | F7 (second review) |
| 2026-12-22 | Documented how local environment variables reach the API and added the step to the run criterion (increment 1) and the clean-checkout check | F8 (second review) |
| 2026-12-22 | Renumbered so the release check is last: employee deactivation 21 is now 20, pet owner screens 20 is now 21 and depends on 19 and 20. Increments 1 to 19 keep their numbers. Numbers in earlier rows are the old ones | F9 (second review) |
| 2026-12-23 | Added BR-21 (pet date of birth not later than today in the clinic time zone) to increment 10, with a completion criterion and coverage row | New requirement from the user |
| 2026-12-25 | Corrected the counts in increment 8: eight statuses, 64 pairs and 51 unlisted pairs | `TASK.md` section 5 has eight statuses; found while implementing increment 8 |
| 2026-12-27 | BR-9 now copies the name as well as the unit price to a line item (increment 15); `TASK.md` changed to match | Decided by the user: renaming a service or medication must not change existing items |
| 2026-12-27 | Added BR-22 (a prescription keeps the medication name and dosage form it was written with) to increment 16, with a completion criterion and coverage row; `TASK.md` changed to match | Decided by the user: later medication changes must not affect existing prescriptions |
