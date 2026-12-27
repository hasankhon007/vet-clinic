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

## Increment 2: Sign-in API, roles and seeded accounts

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - Domain: `Role`, `User`, `Employee` in `Domain/Users`. Tables `Users` (unique `Email`) and `Employees` (unique `UserId`, `IsActive` default true), migration `AddUsersAndEmployees`.
  - Endpoints: `POST /api/auth/login` (`{ email, password }` to `{ accessToken, expiresAt }`), `GET /api/auth/me` (`{ id, email, role, employeeId }`, role as its name).
  - Application `Auth`: `SignInHandler`, `GetCurrentUserHandler`, `UserAccount` (`MayBeUsed`), `ICurrentUser`, `IUserAccounts`, `IPasswordHashing`, `IAccessTokenIssuer`; `AuthenticationFailedException` (401).
  - Infrastructure: JWT bearer setup, per-request `AccountCheck`, `DevelopmentSeeder`, `TimeProvider` registration.
  - WebApi: `Policies` (`Administrator`, `Veterinarian`, `Staff`, `AnyRole`), fallback policy requiring authentication, `HttpCurrentUser`.
  - New variables `Jwt__SigningKey` and `Seed__Password` in `.env.example` and the README.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 7 passed, Integration 51 passed, 0 failed, 0 skipped. Before the increment: Domain 1, Integration 12, all passed. `dotnet build backend/VetClinic.slnx --no-incremental`: 0 warnings, 0 errors.
- **Criteria:**
  - Sign-in and roles: `AuthTests.Seeded_account_signs_in_and_me_returns_its_role` (three roles), `Wrong_password_and_unknown_email_return_the_same_401`, `Request_without_a_token_returns_401_as_problem_details`, `RolePolicyTests.Role_policy_admits_only_its_roles` (403 cases, on test routes that use the application's policies).
  - Enumeration: `EndpointAuthorizationTests` passes. With the role policy temporarily removed from `/api/auth/me` it failed.
  - Deactivation: `AuthTests.Deactivated_employee_loses_the_issued_token_and_cannot_sign_in` (administrator and veterinarian). With the account check temporarily removed it failed.
  - Seed: `StartupTests.Starting_again_does_not_duplicate_or_change_the_seeded_accounts`. Also on a copy of `git ls-files -co --exclude-standard` with a throwaway Compose project: the API was started twice, both times the three accounts signed in and the database held 3 users and 2 employees. The project and its volume were removed.
- **Manual checks:** none
- **Decisions and deviations:**
  - Packages in Infrastructure: `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.16 (JWT validation and issuing), `Microsoft.Bcl.Cryptography` 10.0.16 (overrides the 10.0.2 that JwtBearer brings in, which has a known vulnerability, GHSA-jhxf-6qff-p2jg), and a framework reference to `Microsoft.AspNetCore.App` (for `PasswordHasher<T>`).
  - Access tokens last 8 hours and carry only the user ID. Role and employee ID are read from the database on each request.
  - A staff account without an active employee record cannot be used.
  - Emails are stored trimmed and in lower case, so sign-in ignores letter case.
  - Because of the fallback policy, an anonymous request to an unknown route now returns 401, not 404. `ProblemDetailsTests` now signs in before calling its test routes; its assertions are unchanged.
  - Handlers are registered in `Program.cs`, so Application needs no dependency injection package.
  - `ApiFixture` now starts the host when the run begins, so that parallel derived factories do not seed at the same time.
  - Fix after review: sign-in with an unknown email now verifies the password against a dummy hash, so it costs the same as a wrong password (`AuthTests.Sign_in_with_an_unknown_email_still_verifies_the_password`; Integration now 52 passed).
- **For later increments:**
  - Every endpoint needs `.RequireAuthorization(Policies.X)`, or `EndpointAuthorizationTests` fails. Register new handlers in `Program.cs`.
  - Increment 13 adds the deleted owner case to `UserAccount.MayBeUsed` and to the query in `Infrastructure/Persistence/UserAccounts.cs`.
  - Test helpers on `ApiFixture`: `CreateClientAsync(role)`, `SignedInAsync(client, email)`, `CreateUserAsync(role)`, `SeededEmail(role)`, `Password`.
  - A local `.env` created before this increment needs `Jwt__SigningKey` and `Seed__Password`, or the API and `dotnet ef` do not start (`dotnet ef` needs only the signing key and the connection string).

## Increment 3: Frontend foundation and sign-in screen

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - `shared/api`: `apiRequest`/`apiSend` (adds the token, reads problem details into `ApiError` with `fieldErrors`, ends the session on a 401), the token store in `session.ts`, `useSession`. `shared/queryClient.ts`.
  - `shared/ui`: `TextField` (label and field errors), `Button`, `ErrorMessage`, `LoadingState`.
  - `features/auth`: `SignInPage`, `useCurrentUser`, `RequireSession`, `RequireRole`. `features/health`: `ApiStatus`, shown on the sign-in page.
  - `features/layout`: `AppLayout` with sign-out, `pages.ts` (paths, titles and allowed roles), home, placeholder and not-found pages.
  - Test utilities in `src/test`: `setup.ts`, `fakeApi.ts` (fakes `fetch`), `renderApp.tsx`.
  - Tailwind CSS through `@tailwindcss/vite`; `npm test` script (`vitest run`). README updated. No backend changes.
- **Tests:** `npm --prefix frontend test`: 15 passed, 0 failed, 0 skipped (there were no frontend tests before). Backend, run before the increment: Domain 7 passed, Integration 52 passed.
- **Criteria:**
  - Build, lint, test: all three succeeded, in the repository and, after `npm ci`, on a copy of `git ls-files -co --exclude-standard`.
  - Tests: `App.test.tsx`: `successful sign-in as ... opens the layout of that role` (three roles), `a 401 shows the message of the server and stays on sign-in`, `... without a token shows sign-in`.
  - Seeded accounts: with the API and the Vite server running, headless Chrome at `http://localhost:5173` signed in as `admin@`, `vet@` and `owner@vetclinic.local`. Navigation: administrator Appointments, Owners, Pets, Employees, Services, Medications; veterinarian the same without Employees; pet owner My profile, My pets, My appointments, My payments. A wrong password showed the server's message, and `/owners` without a token led to `/sign-in`.
- **Manual checks:** at `http://localhost:5173`, sign in with each of the three seeded accounts, check the navigation, and sign out.
- **Decisions and deviations:**
  - Packages: `react-router` 8.5 (routing), `@tanstack/react-query` 5 (server state), `tailwindcss` and `@tailwindcss/vite` 4 (styling), and for tests `vitest` 5, `jsdom` 31, `@testing-library/react` 16, `@testing-library/dom` 10 (its peer) and `@testing-library/user-event` 14.
  - The README now asks for Node.js 22.22.2+, 24.15+ or 26+ (was 22.12+), as `react-router` and `jsdom` require it.
  - The token is kept in `sessionStorage`: it survives a reload and ends when the tab is closed. A new tab asks for sign-in again.
  - The pages in the navigation of each role are a choice of this increment: veterinarians see Services and Medications (staff may read them) but not Employees.
- **For later increments:**
  - Send every request with `apiRequest` (JSON answer) or `apiSend` (body not needed). `ApiError.fieldErrors` goes to `TextField`'s `errors`.
  - To build a page, give its path in `App.tsx` its own element instead of `PlaceholderPage`, keeping `RequireRole`. Sub-routes such as a detail page need their own route with `RequireRole`.
  - `useCurrentUser()` returns the signed-in user under the protected routes. The query cache is cleared when the session ends.
  - Tests use `fakeApi` with keys such as `'GET /api/owners'` (the path includes the query string) and `renderApp(path)`; `startSession('token')` signs in.

## Increment 4: Employee management

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - Endpoints, administrator only: `GET /api/employees`, `GET /api/employees/{id}`, `POST /api/employees` (`{ fullName, role, specialization, email, password }`, 201), `PUT /api/employees/{id}` (`{ fullName, specialization }`). Responses: `{ id, fullName, role, specialization, email, isActive }`.
  - `GET /api/veterinarians` for staff: `{ id, fullName, isActive }`, including deactivated ones, ordered by name.
  - Domain: `Employee.Update`, `Employee.IsEmployeeRole`, `Employee.MayHaveSpecialization`, field length constants on `Employee` and `User`.
  - Application `Employees` (one handler per use case, `IEmployeeStore`), `Infrastructure/Persistence/EmployeeStore`. No schema change and no migration.
  - UI: `features/employees` with the list (`/employees`), the new form (`/employees/new`) and the edit form (`/employees/:id`); `shared/ui/SelectField`.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 10 passed, Integration 90 passed, 0 failed, 0 skipped (before: 7 and 52). `npm --prefix frontend test`: 27 passed, 0 failed, 0 skipped (before: 15). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded.
- **Criteria:**
  - Create, sign-in and refusals: in `EmployeeApiTests`, `Created_employee_is_returned_and_can_sign_in_with_the_role`, `Specialization_for_an_administrator_returns_400_and_creates_nothing`, `Email_of_any_account_in_another_letter_case_returns_409_and_creates_nothing`, `Only_an_administrator_may_manage_employees`.
  - Update: `Updated_name_and_specialization_are_returned_by_a_following_get`, `Rejected_update_of_an_administrator_returns_400_and_changes_nothing`, `Update_leaves_role_email_password_and_active_flag_unchanged`.
  - Form: `employees.test.tsx`, `shows validation errors of the server next to their fields`.
  - UI creation: `employees.test.tsx`, `creates a veterinarian, who then appears in the list`, and a successful build. With a throwaway database, the create, list and veterinarian requests were also sent through the Vite proxy to the running API (201, 400, 200). Not tried in a browser.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Employees, create a veterinarian and see it in the list; edit its name and specialization; sign out and sign in as the new veterinarian.
- **Decisions and deviations:**
  - Full name and specialization allow up to 200 characters (the column sizes). The initial password needs at least 8 characters, as the seed password does.
  - Specialization is optional for a veterinarian, as in increment 2. A blank one is stored as none, so a blank one for an administrator is not an error.
  - The list and get endpoints for employees are for administrators only; veterinarians use `/api/veterinarians`.
  - A duplicate email is refused by a check and, for simultaneous requests, by the unique index.
- **For later increments:**
  - Increment 5 creates owner logins: the email and password checks are in `CreateEmployeeHandler` and can be moved where both use them. `EmployeeStore.AddAsync` shows how the unique email index becomes a 409.
  - Booking screens (10) should offer only veterinarians with `isActive` true.
  - A new built page goes into `pageElements` in `App.tsx`. `SelectField` is available for choices.

## Increment 5: Owner management and search

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - Domain: `Owners/Owner` (`Update`, `LinkLogin`, `DeletedAt`) and `Owners/PhoneNumber.TryNormalize` (A7). Table `Owners`, migration `AddOwners`: indexes `IX_Owners_Phone`, `IX_Owners_Phone_Active` (unique where `DeletedAt` is null) and `IX_Owners_UserId` (unique). `UserId` is a concurrency token, so simultaneous requests cannot give one owner two accounts.
  - Endpoints: `GET /api/owners?search=` and `GET /api/owners/{id}` for staff; `POST /api/owners` (201), `PUT /api/owners/{id}` (`{ fullName, phone, email }`) and `POST /api/owners/{id}/login` (`{ email, password }`, 200) for administrators. Responses: `{ id, fullName, phone, email, loginEmail }`.
  - Application `Owners` (one handler per use case, `IOwnerStore`), `Infrastructure/Persistence/OwnerStore`. The email and password checks moved to `Application/Auth/AccountInput`, used by employees and owners.
  - The seeder adds `Seeded Pet Owner` (`+998900000001`), linked to the seeded pet owner account, also to a database that already has that account.
  - UI: `features/owners` with search (`/owners?search=`), detail with the create-login form (`/owners/:id`), new (`/owners/new`) and edit (`/owners/:id/edit`). README updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 33 passed, Integration 128 passed, 0 failed, 0 skipped (before: 10 and 90). `npm --prefix frontend test`: 40 passed, 0 failed, 0 skipped (before: 27). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded.
- **Criteria:**
  - Phone, uniqueness, search and refusals: in `OwnerApiTests`, `Phone_with_spaces_and_dashes_is_stored_as_plus_and_digits`, `Missing_or_invalid_field_returns_400_naming_it_on_create_and_update`, `Phone_of_another_active_owner_returns_409_and_creates_nothing`, `Phone_of_a_deleted_owner_can_be_used_again` (`DeletedAt` set directly), `Search_finds_an_owner_by_part_of_the_name_in_another_letter_case_and_by_phone`, `Only_an_administrator_may_change_owners_and_create_logins`, `Owners_are_read_by_staff_only`.
  - Update: `Updated_name_phone_and_email_are_returned_by_a_following_get`, `Changing_the_phone_to_another_active_owners_phone_returns_409_and_changes_nothing`, `Saving_an_owner_with_their_own_unchanged_phone_succeeds`.
  - Login: `Created_login_signs_in_as_a_pet_owner`, `Login_with_an_email_of_any_account_returns_409_and_creates_nothing`, `Second_login_for_an_owner_returns_409_and_creates_nothing`, `Only_an_administrator_may_change_owners_and_create_logins` (veterinarian 403). `Simultaneous_logins_for_one_owner_create_one_account` failed with the concurrency token temporarily removed.
  - Frontend tests: `owners.test.tsx`, groups `owner search`, `owner form` and `create-login form` (`shows that the email is already used`).
  - UI search and creation: `owners.test.tsx`, `says that a phone has no match, and creates the owner`, and a successful build. With a throwaway database, the search and create requests were also sent through the Vite proxy to the running API (empty result, 201, then found; veterinarian create 403). Not tried in a browser.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Owners, search a new phone number such as `+998 90 111 22 33`, see that nothing matches, and create the owner; edit them; create their login, sign out and sign in with it. As `vet@vetclinic.local`, open Owners and an owner and check that nothing can be changed.
- **Decisions and deviations:**
  - One search field serves name and phone. A phone matches only as a whole number with its leading `+` (A7, A8); spaces, dashes and brackets in the search are ignored.
  - The owner's contact email is separate from the login email, is not unique and keeps its letter case.
  - Full name allows up to 200 characters, as for employees. The initial password needs at least 8 characters.
  - The owner list is not paginated, as neither `TASK.md` nor the plan asks for it.
  - If an owner entered by hand already has the seeded phone number, the seeder adds no record.
- **For later increments:**
  - Nothing sets `DeletedAt` yet. Increment 13 must add the rest: leave deleted owners out of search (`OwnerStore.SearchAsync`), mark them in the response of get, answer 409 to update and create-login on them, and block their sign-in.
  - `OwnerStore.SaveChangesAsync` turns a concurrent change of `UserId` and a duplicate active phone into 409.
  - Increment 6 adds pets to `OwnerDetailPage`; `LoadedOwner` handles its loading and error states.
  - `ILike` searches need the pattern characters escaped, as `OwnerStore.EscapeLike` does.

## Increment 6: Pet management and search

- **Date:** 2026-12-23
- **Result:** completed
- **Built:**
  - Domain: `Pets/Pet` (`Update` has no owner, A18; `DeletedAt`), `Species` (Dog, Cat, Other), `Sex` (Male, Female, Unknown) and `ChipNumber.Normalize`. Table `Pets`, migration `AddPets`: extension `pg_trgm`, indexes `IX_Pets_ChipNumber`, `IX_Pets_ChipNumber_Active` (unique where `DeletedAt` is null), `IX_Pets_Name` (GIN trigram) and `IX_Pets_OwnerId`.
  - Endpoints: `GET /api/pets?search=&ownerId=` and `GET /api/pets/{id}` for staff; `POST /api/pets` (`{ ownerId, name, species, breed, sex, dateOfBirth, coloring, chipNumber }`, 201) and `PUT /api/pets/{id}` (the same without `ownerId`) for administrators. Responses add `id` and `ownerName`.
  - Application `Pets` (one handler per use case, `IPetStore`), `Infrastructure/Persistence/PetStore`. `LikePattern` now holds the `ILIKE` escaping used by owners and pets.
  - UI: `features/pets` with search (`/pets?search=`), pet page (`/pets/:id`), new (`/owners/:id/pets/new`) and edit (`/pets/:id/edit`) forms, and the pet list on the owner page. `shared/ui/SearchForm` moved out of the owner list. README updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 47 passed, Integration 165 passed, 0 failed, 0 skipped (before: 33 and 128). `npm --prefix frontend test`: 50 passed, 0 failed, 0 skipped (before: 40). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded. No new packages.
- **Criteria:**
  - Uniqueness, search and refusals: in `PetApiTests`, `Chip_number_of_another_active_pet_returns_409_and_creates_nothing`, `Two_pets_without_a_chip_number_are_allowed`, `Chip_number_of_a_deleted_pet_can_be_used_again` (`DeletedAt` set directly), `Search_finds_a_pet_by_part_of_the_name_ignoring_case_and_by_chip_number`, `Only_an_administrator_may_change_pets` (veterinarian 403 on create and update; pet owner 403 on both) and `Pets_are_read_by_staff_only` (pet owner 403 on list and get).
  - Update: `Updated_fields_are_returned_by_a_following_get_and_the_owner_stays`, `Changing_the_chip_number_to_another_active_pets_returns_409_and_changes_nothing`, `Saving_a_pet_with_its_own_unchanged_chip_number_succeeds`.
  - Frontend tests: `pets.test.tsx`, groups `pet search` and `pet form`.
  - UI adding and finding: `pets.test.tsx`, `adds a pet to an owner, which is then found by part of its name`, and a successful build. With a throwaway database, create (201), duplicate chip (409), veterinarian create (403) and search by part of the name were also sent through the Vite proxy to the running API. Not tried in a browser.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Owners and an owner, choose Add pet, save it, then open Pets and search part of its name and its chip number; edit the pet. As `vet@vetclinic.local`, open the same owner and pet and check that nothing can be changed.
- **Decisions and deviations:**
  - Only the chip number is optional, as in `TASK.md` section 3; breed, date of birth and coloring are required. Name, breed and coloring allow up to 200 characters.
  - `TASK.md` does not list the values of sex. They are Male, Female and Unknown.
  - In this increment the date of birth was not checked against today. Increment 10 added the check (BR-21): a date later than today in the clinic time zone is refused.
  - A chip number is stored without spaces and dashes and in upper case, at most 32 characters, with no required format. Search matches the whole stored value (A8).
  - A missing or unknown owner on create returns 400 on `ownerId`.
  - The pet list is not paginated, as neither `TASK.md` nor the plan asks for it.
  - The fake API in `owners.test.tsx` now answers the pet list of the owner page; no assertion changed.
- **For later increments:**
  - Nothing sets `Pet.DeletedAt` yet. Increment 13 must leave deleted pets out of `PetStore.SearchAsync` (search and owner page), mark them in the response of get, answer 409 to update, and refuse a pet for a deleted owner (`PetStore.OwnerExistsAsync` and `CreatePetHandler`).
  - The booking pet search (10) can use `GET /api/pets?search=`; the response has `ownerName`.
  - Increment 18 adds history to `PetDetailPage`; `LoadedPet` handles its loading and error states.

## Increment 7: Price list: services and medications

- **Date:** 2026-12-25
- **Result:** completed. A first attempt on the same day was blocked before any code was written, because the Docker daemon was not running and all integration tests failed. The user started Docker and the increment was run again from the beginning.
- **Built:**
  - Domain `Catalog`: `Service`, `Medication` (`Update`, `Activate`, `Deactivate`), `ServiceCategory` (Examination, Vaccination, Diagnostics, Surgery, Other), `Price.IsValid` (BR-10) and `CatalogCode.Normalize`. Tables `Services` (unique `IX_Services_Code`) and `Medications` (unique `IX_Medications_Sku`), prices `numeric(12,2)`, migration `AddPriceList`.
  - Endpoints for staff: `GET /api/services?active=` and `GET /api/services/{id}`; for administrators: `POST /api/services` (201), `PUT /api/services/{id}`, `POST /api/services/{id}/activate` and `/deactivate` (200, no body needed). The same six under `/api/medications`. Without `active` the list has all items.
  - Bodies: service `{ code, name, category, durationMinutes, price }`, medication `{ sku, name, dosageForm, purchasePrice, salePrice }`. Responses add `id` and `isActive`.
  - Application `Catalog` (one handler per use case, `IServiceStore`, `IMedicationStore`), `Infrastructure/Persistence/ServiceStore` and `MedicationStore`.
  - UI: `features/catalog` with the lists (`/services`, `/medications`), new (`/new`) and edit (`/:id/edit`) forms, and activation with a confirmation before deactivating. README updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 74 passed, Integration 247 passed, 0 failed, 0 skipped (before: 47 and 165). `npm --prefix frontend test`: 74 passed, 0 failed, 0 skipped (before: 50). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded. No new packages.
- **Criteria:** the tests are in `ServiceApiTests` and `MedicationApiTests`, which have the same cases.
  - Refusals and deactivation: `Code_of_another_service_returns_409_and_creates_nothing` and `Sku_of_another_medication_...`; `Missing_or_invalid_field_returns_400_naming_it_on_create_and_update` (prices 10.005, 0.001 and -0.01); `Deactivated_..._leaves_the_active_list_stays_readable_and_can_be_reactivated`; `No_delete_route_exists`; `Only_an_administrator_may_change_...` (veterinarian 403 on create, update, activate and deactivate).
  - Update and reactivation: `Updated_fields_are_returned_by_a_following_get_and_the_active_flag_stays`, `Changing_the_..._to_one_already_in_use_returns_409_and_changes_nothing`, `Saving_a_..._with_its_own_unchanged_..._succeeds`, and the deactivation test above for the reactivated item.
  - Frontend: `catalog.test.tsx`, for both lists: `creates an item, which then appears in the list`, `edits an item in a form filled with its values`, `deactivates an item only after a confirmation, and activates it again`.
  - Also, with a throwaway database, create, duplicate, invalid, deactivate, active-only list, get and DELETE (405) requests were sent through the Vite proxy to the running API. The pages were not tried in a browser.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Services, create one, edit its price, deactivate it (cancel once first) and activate it again; do the same under Medications. As `vet@vetclinic.local`, check that both lists can be read and nothing can be changed.
- **Decisions and deviations:**
  - Codes and SKUs are trimmed and stored in upper case, at most 50 characters, so letter case does not make two items of one. An inactive item keeps its code. A service and a medication may share one.
  - All fields are required. A price of zero is allowed. The duration is in whole minutes, above zero. Name and dosage form allow up to 200 characters.
  - The sale price may be lower than the purchase price, as no requirement forbids it.
  - The lists in the UI show all items with their status; the `active` filter is only in the API. The lists are not paginated, as neither `TASK.md` nor the plan asks for it.
- **For later increments:**
  - Pickers for line items (15) and prescriptions (16) use `GET /api/services?active=true` and `GET /api/medications?active=true`. The server must still refuse inactive items (`IsActive`).
  - `useServices` and `useMedications` load all items, including inactive ones. Give the pickers their own query under the same key prefix, so that a change in the price list refreshes them.
  - `ActivationAction` holds the inline confirmation; move it to `shared/ui` when deletion (13) or employee deactivation (20) needs one.

## Increment 8: Appointment state machine

- **Date:** 2026-12-25
- **Result:** completed
- **Built:** in `Domain/Appointments`: `AppointmentStatus` (eight statuses), `AppointmentStateMachine` with `Check` (decides about one transition) and `GetAvailable` (transitions of a user from a status), and their types `TransitionActor`, `TransitionFacts`, `TransitionResult`, `TransitionOutcome`, `GuardFailure` and `AvailableTransition`. No endpoints, tables or screens.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 196 passed, Integration 247 passed, 0 failed, 0 skipped (before: 74 and 247). `dotnet build --no-incremental`: 0 warnings, 0 errors. No new packages. The frontend was not changed or run.
- **Criteria:** the tests are in `AppointmentStateMachineTests`.
  - Success of each edge: `Listed_edge_is_allowed_for_its_actor_when_its_guards_are_met` (13 cases).
  - Guards: `Edge_is_forbidden_for_every_other_actor` (13 edges, three other actors each), `Missing_or_blank_reason_is_refused` (T6, T8, T9, R1 to R4), `T3_without_a_diagnosis_or_a_line_item_fails_its_guard`, `T4_with_a_balance_other_than_zero_fails_its_guard`, `R2_with_a_line_item_or_a_prescription_fails_its_guard`.
  - All pairs: `Only_the_listed_pairs_are_accepted` passes for 64 pairs: 13 are accepted and 51 are not listed, including all 16 out of `Closed` and `Cancelled`.
  - References: `VetClinic.Domain.csproj` has no package, project or framework reference, and `DomainDependencyTests` passes.
- **Manual checks:** none
- **Decisions and deviations:**
  - The plan said seven statuses, 49 pairs and 36 unlisted ones. `TASK.md` section 5 has eight statuses, so there are 64 pairs and 51 unlisted ones. `TASK.md` was followed, and the plan was corrected on 2026-12-25.
  - `GetAvailable` does not apply the data guards. A user is offered T3 without a diagnosis, for example, and learns from the refusal what is missing, as increment 12 shows guard failures from problem details.
  - When a data guard fails, the result lists every failure, not only the first.
  - Any balance other than zero fails T4, also a negative one.
- **For later increments:**
  - Increment 11 maps `TransitionOutcome`: `NotListed` 409, `Forbidden` 403, `ReasonRequired` 400, `GuardFailed` 409. The messages for `GuardFailure` are to be written there. `Check` already runs its checks in that order.
  - Pass the stored diagnosis as it is; the state machine treats blank text as missing. `assignedVeterinarianId` is the employee ID, not the user ID.

## Increment 9: Booking and scheduling API

- **Date:** 2026-12-25
- **Result:** completed
- **Built:**
  - Domain: `Appointments/Appointment` (`Reschedule`, `MayBeRescheduled`, `MayMoveTo`, `MayStartAt`, `IsValidDuration`) with all fields of `TASK.md` section 3. Table `Appointments`, migration `AddAppointments`: extension `btree_gist`, exclusion constraint `EX_Appointments_NoOverlap` (added with SQL), indexes on pet, veterinarian and administrator.
  - Endpoints: `GET /api/appointments/{id}` for staff; `POST /api/appointments` (`{ petId, veterinarianId, startTime, durationMinutes, complaint }`, 201) and `PUT /api/appointments/{id}` (the same without `petId`) for administrators. Responses: `{ id, petId, petName, veterinarianId, veterinarianName, administratorId, administratorName, startTime, durationMinutes, endTime, complaint, status }`.
  - Application `Appointments` (one handler per use case, `IAppointmentStore`) and `Transactions/ITransactionRunner`; `IEmployeeStore.LockAsync`. Infrastructure: `AppointmentStore`, `TransactionRunner`. README updated. No screens.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 207 passed, Integration 308 passed, 0 failed, 0 skipped, three runs in a row (before: 196 and 247). `dotnet build --no-incremental`: 0 warnings, 0 errors. No new packages. The frontend was not changed or run.
- **Criteria:** the tests are in `AppointmentApiTests`.
  - Scheduling rules: `Overlap_returns_409_on_booking_and_rescheduling_and_changes_nothing`, `Appointments_back_to_back_are_booked_and_rescheduled`, `Cancelled_appointment_does_not_block_its_slot`, `Appointment_may_start_now_but_not_a_second_earlier`, `Omitted_duration_gives_30_minutes`, `Changing_time_duration_veterinarian_or_complaint_outside_Scheduled_returns_409` (seven statuses), `Only_an_administrator_may_book_and_reschedule`.
  - Invalid input: `Missing_or_invalid_field_returns_400_naming_it_on_booking_and_rescheduling` (duration 0 and -1, start in the past), `Assignee_who_is_not_a_veterinarian_returns_400_on_booking_and_rescheduling`, `Start_that_has_passed_can_be_kept_but_not_moved_within_the_past`. Each compares the appointment before and after.
  - Deactivated veterinarian: `Deactivated_veterinarian_returns_409_on_booking_and_rescheduling`, `Rescheduling_that_keeps_a_deactivated_veterinarian_returns_409`. `Booking_and_rescheduling_wait_for_a_deactivation_in_progress` failed with the row lock temporarily removed.
  - Parallel requests: `Two_parallel_requests_for_one_slot_book_one_appointment`. It and the overlap tests failed with the constraint temporarily disabled.
- **Manual checks:** none
- **Decisions and deviations:**
  - Only the database constraint decides about overlaps; there is no second check in code. Its violation becomes the 409.
  - `startTime` must be ISO 8601 with an offset or `Z`. Without one it returns 400, as it would otherwise be read in the time zone of the server.
  - The complaint is required, at most 2000 characters, as `TASK.md` does not mark it optional.
  - The default of 30 minutes applies to booking only. A `PUT` without a duration returns 400, so that leaving it out cannot shorten an appointment. There is no maximum duration.
  - An unknown pet or a wrong assignee returns 400; a deleted pet returns 409, following A19. An appointment that is not `Scheduled` returns 409 before its input is checked.
  - The responsible administrator is stored as an employee ID, like the veterinarian, and does not change when another administrator reschedules.
  - Rescheduling locks the current veterinarian as well as the new one, in ID order. Otherwise two appointments that swap veterinarians at the same time can deadlock.
  - The weight column is `numeric(8,3)`, in kilograms, as `TASK.md` gives no unit. The four medical fields are stored but not in the response yet.
  - `FixedClock` moved from `AuthTests` to its own file; no assertion changed.
- **For later increments:**
  - A command that changes an appointment runs inside `ITransactionRunner.RunAsync` and starts with `IAppointmentStore.LockAsync`. Employees are locked after the appointment, with `IEmployeeStore.LockAsync`.
  - Increment 11: a status change makes PostgreSQL check the overlap constraint again. Locking the veterinarian after the appointment keeps it from deadlocking with a simultaneous booking.
  - Increment 13 must lock the pet row in `BookAppointmentHandler`, which now only reads it.
  - Test helpers: `ApiFixture.CreateAppointmentAsync(status, veterinarianId, startTime)`, `CreateVeterinarianAsync()` and `CreatePetAsync()`. `FixedTimeApi` (a class fixture) is the API with its clock at 2030-01-07 09:00 UTC.

## Increment 10: Appointments table and booking screens

- **Date:** 2026-12-26
- **Result:** completed
- **Built:**
  - Endpoint for staff: `GET /api/appointments?status=&from=&to=&veterinarianId=&petId=&page=&pageSize=`, ordered by start, answering `{ items, page, pageSize, totalCount }`. `ListAppointmentsHandler`, `IAppointmentStore.ListAsync`. No schema change and no migration.
  - `Domain/Clinic/ClinicTimeZone` (calendar date of a moment, UTC start of a date), set by `Clinic__TimeZone` (default `Asia/Tashkent`). `GET /api/auth/me` now has `timeZone`; appointment responses have `canBeRescheduled`.
  - BR-21: `Pet.MayBeBornOn`; creating or updating a pet with a later date of birth returns 400 on `dateOfBirth`.
  - UI: `features/appointments` with the table (`/appointments`), booking (`/appointments/new`), the read-only page (`/appointments/:id`) and rescheduling (`/appointments/:id/edit`); `PetPicker`; `shared/clinicTime.ts` (formats and reads clinic time), `shared/ui/TextAreaField`, `useClinicTimeZone`. README and `.env.example` updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 218 passed, Integration 334 passed, 0 failed, 0 skipped (before: 207 and 308). `npm --prefix frontend test`: 95 passed, 0 failed, 0 skipped (before: 74), also with `TZ=Pacific/Auckland` and `TZ=Asia/Tashkent`. `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded. No new packages.
- **Criteria:**
  - Filters and paging: in `AppointmentListApiTests`, `Status_filter_...`, `Veterinarian_filter_...`, `Pet_filter_...`, `Filters_are_combined`, `Pages_split_the_list_and_keep_the_total_count`; the date filter below.
  - Date range: `Date_range_includes_both_dates_in_the_clinic_time_zone`.
  - Browser time zone: `appointments.test.tsx` runs with `TZ=America/New_York` (checked by `runs in a browser time zone other than the clinic one`); `shows times in the clinic time zone in the table and on the page`, `books with 30 minutes, ...` and `is filled with the current values and submits the changed ones in clinic time`.
  - Filters, paging, overlap: `sends every filter with the request and can remove them`, `moves between pages and returns to the first one when a filter changes`, `shows that the slot is taken and keeps the entered values`.
  - Reschedule form: group `reschedule form`.
  - UI booking: `books with 30 minutes, after which the appointment is found by filtering on the pet`, and a successful build. With a throwaway database, book (201), overlap (409) and the list filtered by pet and date (one result) were also sent through the Vite proxy to the running API. Not tried in a browser.
  - Date of birth: `PetApiTests.Date_of_birth_after_today_in_the_clinic_time_zone_returns_400_and_today_is_accepted`, with a clock at which the UTC date is still the day before.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Appointments and choose Book appointment; find a pet, pick a veterinarian and a start, book, and check that the page shows the entered time. Go to Appointments, filter by that pet, then by status and dates. Reschedule it, and try to book the same slot again. As `vet@vetclinic.local`, check that the table and page can be read and there is nothing to book or change.
- **Decisions and deviations:**
  - The page size is 20 by default and at most 100; a larger one returns 400. The UI has no page size choice. The status filter takes one status.
  - The response says whether the appointment may be rescheduled, so that the UI does not repeat BR-5.
  - `Pet` now takes today's date in its constructor and `Update`, so that the entity enforces BR-21. Existing tests were adjusted to the new signature and response field; no assertion was removed.
  - `ClinicTimeZone` is in Domain, so that it has unit tests. The API does not start with an unknown or non-IANA zone.
  - The reschedule form sends an untouched start exactly as stored, so that saving does not move it (A6).
  - In a zone with daylight saving, a time that the clocks skip is shifted by the UI, not refused. `Asia/Tashkent` has none.
- **For later increments:**
  - Show every time with `formatDateTime(moment, useClinicTimeZone())`. Tests must give `timeZone` in the faked `GET /api/auth/me` when a page shows times.
  - Increment 11 adds the available transitions to `AppointmentDetails`; the list and the page share it and its projection `AppointmentStore.Details`.
  - Increment 12 adds status actions and the audit log to `AppointmentPage`; invalidate `appointmentsKey` after a change.
  - Increment 13: `PetPicker` uses the pet search, so deleted pets leave it once the search leaves them out.

## Increment 11: Transition API and audit log

- **Date:** 2026-12-26
- **Result:** completed
- **Built:**
  - Endpoints: `POST /api/appointments/{id}/transitions` for staff (`{ to, reason }`, 200 with the appointment) and `GET /api/appointments/{id}/audit` for administrators (`{ id, userId, userName, time, action, oldValue, newValue, reason }`, the oldest first).
  - Appointment responses, also in the list, have `availableTransitions` (`{ to, requiresReason }`) for the user who reads them.
  - Domain: `Appointment.ChangeStatus` (asks the state machine and is the only way to another status), `Audit/AuditEntry` and `AuditAction` (`Booked`, `StatusChanged`).
  - Table `AuditEntries`, migration `AddAuditEntries`, with the trigger `TR_AuditEntries_AppendOnly` (added with SQL). `AppDbContext` refuses to save a changed or deleted entry.
  - Application: `TransitionAppointmentHandler`, `Audit/GetAuditLogHandler`, `IAuditLog`, `IAppointmentStore.GetTransitionFactsAsync` (the guard facts). Infrastructure: `AuditLog`. README updated. No screens.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 224 passed, Integration 452 passed, 0 failed, 0 skipped, twice in a row (before: 218 and 334). `dotnet build --no-incremental`: 0 warnings, 0 errors. No new packages. The frontend was not changed or run.
- **Criteria:** the tests are in `TransitionApiTests` and `AuditLogApiTests`.
  - Edges: `Listed_transition_succeeds_for_its_actor_and_is_recorded` (12 edges, with user, time, old and new value and reason) and `T3_returns_409_naming_what_is_missing_and_changes_nothing`.
  - Unlisted pairs: `Unlisted_transition_returns_409_and_changes_nothing` (51 pairs, each by an administrator and the assigned veterinarian). Its message is checked, so that a failed data guard cannot pass for it.
  - Refusals and rollback: `Transition_by_the_wrong_role_returns_403_and_changes_nothing` (all 13 edges, with R1 to R4 by the veterinarian), `Missing_or_blank_reason_returns_400_and_changes_nothing`, `Audit_log_has_the_changes_of_one_appointment_the_oldest_first` (rollback with a reason), `Transition_by_an_unassigned_veterinarian_returns_403_and_changes_nothing` (T2, T3, T6, T7), `Only_staff_may_ask_for_a_transition` (pet owner 403), `Audit_log_is_read_by_administrators_only` (veterinarian 403).
  - Immutability: `Changing_or_deleting_an_entry_through_the_context_fails`, `Changing_or_deleting_an_entry_with_SQL_fails` (UPDATE, DELETE and TRUNCATE), `No_route_changes_audit_entries`. The first two failed with the guard and the trigger temporarily removed.
  - Added after review: `Status_and_audit_entry_are_both_discarded_when_one_cannot_be_saved` (BR-2). It failed with the two writes temporarily saved separately without a transaction, in either order. `Two_parallel_requests_for_one_transition_change_and_record_it_once` failed with the lock on the appointment temporarily removed.
  - Also, the migration was applied, reverted and applied again on a throwaway database, which was removed.
- **Manual checks:** none
- **Decisions and deviations:**
  - An unknown target status, or a reason of more than 1000 characters, returns 400 before the appointment is read, so before the 404, 409 and 403 checks.
  - A reason given for a transition that needs none is recorded too.
  - The trigger runs once per statement, so that it also refuses `TRUNCATE`, which the plan does not name.
  - The ID of an audit entry is a number from the database, not a GUID as elsewhere, because it gives the order of the entries when times are equal.
  - A transition locks the row of the veterinarian after the appointment, as increment 9 advised. `Transition_waits_for_a_booking_of_the_same_veterinarian_in_progress` failed with the lock temporarily removed.
  - `AppointmentResponse` now holds a list, which record equality compares by reference. Existing tests compare it with `AppointmentAssert.Same`, which compares every field; no assertion was removed. The booking test now expects no transitions for the veterinarian.
  - Appointments booked before this increment have no `Booked` entry.
- **For later increments:**
  - Record a change with `IAuditLog.Add` before the save of the change; both are stored together. Add values to `AuditAction` for line items (15) and payments (17). Old and new values are free text without a length limit.
  - Increments 15, 16 and 17 extend `AppointmentStore.GetTransitionFactsAsync`. Until increment 17 its balance was always zero; since then T4 uses the real balance.
  - Increment 12: `availableTransitions` does not apply the data guards. The `detail` of a 409 says what is missing; a missing reason is a field error on `reason`. The `Appointment` type in the frontend does not have the new field yet.
  - Rows in `AuditEntries` cannot be deleted, also not by a test or a seeder, and they keep their appointment and user from being deleted.

## Increment 12: Appointment page: status actions and audit view

- **Date:** 2026-12-26
- **Result:** completed
- **Built:** in `features/appointments`, on the page `/appointments/:id`: `StatusActions` (one button for each entry of `availableTransitions`), `ReasonDialog` (native modal dialog) and `AuditLog` (table for administrators). `changeStatus` and `useAuditLog` in `api.ts`. README updated. No backend changes.
- **Tests:** `npm --prefix frontend test`: 120 passed, 0 failed, 0 skipped (before: 95), also with `TZ=Pacific/Auckland`. Frontend lint and build succeeded. No new packages. Backend, run before the increment and not changed: Domain 224 passed, Integration 452 passed.
- **Criteria:** the tests are in `appointments.test.tsx`, groups `status actions` and `audit log`.
  - Returned transitions: `shows only the transitions that the server returned`, `shows no actions when the server returned no transition`.
  - Reason: `... only with a reason` (T6, T8, T9, R1 to R4): an empty and a blank reason send no request. T1 to T4 and T7 are in `... with one click`, and T5 is in `T5: asks for confirmation before closing, without a reason`.
  - 409: `shows what is missing after a 409 and keeps the status`, `shows a 409 in the dialog and keeps the reason and the status`.
  - Audit section: `is absent and not requested for a veterinarian`.
  - T1, T2, T6 and T7 in the UI: `shows the administrator what they and the veterinarian did`, and a successful build. The same steps were also done in headless Chrome with the API, the Vite server and a throwaway database, which was removed: the administrator then saw the four entries and the booking in the audit log.
- **Manual checks:** at `http://localhost:5173`, book an appointment with the seeded veterinarian as `admin@vetclinic.local` and move it to Checked in. As `vet@vetclinic.local`, move it to In progress, try Ready and read what is missing, move it to On hold (try without a reason first) and back to In progress. As the administrator, open it again and read the audit log.
- **Decisions and deviations:**
  - The buttons are named after the target status, such as "Move to On hold", so that the UI holds no table of edges.
  - The dialog also serves as the confirmation before cancelling. A transition without a reason happens with one click, except the final one to `Closed`, which asks for confirmation.
  - Changed after review, at the user's request: closing (T5) no longer happens with one click but asks for confirmation in `ConfirmDialog`, which `ReasonDialog` now uses too. Test: `T5: asks for confirmation before closing, without a reason`; frontend tests still 120 passed, lint and build succeeded. `.claude/rules/ui.md` updated.
  - After a refusal the appointment is loaded again, because a 409 can mean that somebody else changed it. The message stays.
  - Messages of the server use the status names of the API, such as `CheckedIn`, while the page shows "Checked in".
  - jsdom has no modal dialogs, so `src/test/setup.ts` has a small stand-in. Keeping the focus inside and the Escape key were checked in Chrome only.
- **For later increments:**
  - Every query about an appointment under `appointmentsKey` is refreshed after a status change. Invalidate the same key after a change of medical fields, line items, prescriptions or payments, so that the audit log is refreshed too.
  - New audit actions (15, 17) need their name in `AuditEntry['action']` and `actionNames` in `AuditLog.tsx`. A value that is not a status is shown as the API sends it.
  - Tests that open the appointment page as an administrator need a route for `GET /api/appointments/{id}/audit`; `signedInAs` in `appointments.test.tsx` has an empty one.

## Increment 13: Soft delete of owners and pets

- **Date:** 2026-12-26
- **Result:** completed
- **Built:**
  - Endpoints for administrators: `DELETE /api/owners/{id}` and `DELETE /api/pets/{id}` (204). Deleting an owner deletes their active pets with the same time. Owner and pet responses have `isDeleted`.
  - Domain: `Owner.Delete`, `Pet.Delete` (a deleted record refuses every change), `AppointmentStateMachine.TerminalStatuses`.
  - Application: `DeleteOwnerHandler`, `DeletePetHandler`, `IAppointmentStore.AnyOpenAsync`. `IOwnerStore.LockAsync` and `IPetStore.LockAsync` replace `FindAsync`; every command that changes an owner or pet, adds a pet or login, or books now locks the row and runs in a transaction.
  - Search and lists leave deleted records out; get by ID and appointments do not. `UserAccount.MayBeUsed` refuses the account of a deleted owner.
  - UI: delete actions with confirmation on the owner and pet pages, which then mark the record as deleted and offer no changes. `shared/ui/DeleteAction` and `DeletedNotice`; `ConfirmDialog` moved from `features/appointments` to `shared/ui`. README updated. No schema change and no migration.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 227 passed, Integration 478 passed, 0 failed, 0 skipped, twice in a row (before: 224 and 452). `npm --prefix frontend test`: 126 passed, 0 failed, 0 skipped (before: 120). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded. No new packages.
- **Criteria:** the backend tests are in `SoftDeleteApiTests`.
  - Deletion: `Open_appointment_keeps_the_pet_and_its_owner_from_being_deleted` (six statuses), `Deleted_pet_leaves_lists_and_search_and_its_past_appointments_stay_readable` and `Deleted_owner_leaves_lists_and_search_together_with_all_their_pets` (only `Closed` and `Cancelled` appointments; read as administrator and veterinarian), `AppointmentApiTests.Deleted_pet_returns_409_and_books_nothing`, `Deleted_owner_loses_the_issued_token_and_cannot_sign_in`, `Only_an_administrator_may_delete_owners_and_pets`.
  - Direct calls: `Updating_or_deleting_a_deleted_pet_returns_409_and_changes_nothing`, `Changing_or_adding_to_a_deleted_owner_returns_409_and_creates_nothing`; both also get the deleted record by ID (200).
  - Frontend: groups `owner deletion` in `owners.test.tsx` and `pet deletion` in `pets.test.tsx`.
  - Locks: `Deletion_waits_for_a_booking_in_progress`, `Writes_to_a_pet_wait_for_its_deletion_in_progress`, `Writes_to_an_owner_wait_for_their_deletion_in_progress`, `Deleting_an_owner_waits_for_a_new_pet_in_progress_and_deletes_it_too`. They failed with the matching lock temporarily removed, and the token test failed with the account check removed.
- **Manual checks:** at `http://localhost:5173`, as `admin@vetclinic.local`, create an owner with a login and two pets and book one pet. Try to delete that pet and the owner and read the message. Cancel the appointment, delete the pet (choose Back once first), and check that it is gone from Pets and from the pet search of the booking form, and that its appointment still opens and links to it. Delete the owner and check that their login no longer signs in. As `vet@vetclinic.local`, check that there is no delete button. Not tried in a browser.
- **Decisions and deviations:**
  - After a deletion the page stays open and marks the record as deleted, instead of going to the list.
  - The appointment response was not extended: it names the pet, and the page of the pet, also a deleted one, names the owner.
  - The login email of a deleted owner stays in use, so a new account cannot take it. No requirement says otherwise. The phone and chip numbers become free (BR-13, BR-14).
  - On `OwnerDetailPage` the pet list and the login form had the same React key, which left the pet list on the page after a deletion. They have different keys now.
  - Tests that set `DeletedAt` in the database now delete through the API. No assertion was removed.
- **For later increments:**
  - Use `AppointmentStateMachine.TerminalStatuses` for "not `Closed` or `Cancelled`", also in queries. Increment 20 needs the same check for a veterinarian.
  - Lock order: owner, then their pets by ID, then employees. Booking locks the pet before the veterinarian.
  - Increment 18: `GET /api/pets/{id}` finds deleted pets and the pet page already marks them. Increment 19 must hide them from pet owners (A14).
  - `shared/ui/ConfirmDialog` can also ask before an employee is deactivated (20).
  - Lock tests read `pg_locks`, not `pg_stat_activity`, which is cached inside a transaction and does not show connections opened later. The lock tests of increments 9 and 11 were changed to do so too and now pass when run alone (b1a980e).

## Increment 14: Medical record fields

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Endpoint: `PUT /api/appointments/{id}/medical-record` for the assigned veterinarian (`{ weight, anamnesis, examinationNotes, diagnosis }`, 200 with the appointment). It replaces all four fields; a missing or blank one becomes empty.
  - Appointment responses have the four fields and `canEditMedicalRecord` for the user who reads them. The list has only the weight and `canEditMedicalRecord`.
  - Domain: `Appointment.CheckMedicalRecordAccess` (BR-6, answers `MedicalRecordAccess`), `Appointment.UpdateMedicalRecord`, `PetWeight`. Application: `UpdateMedicalRecordHandler`. No schema change and no migration.
  - UI: section `MedicalRecord` on the page `/appointments/:id`, with `MedicalRecordForm` when `canEditMedicalRecord` is true and text otherwise. README updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 237 passed, Integration 507 passed, 0 failed, 0 skipped (before: 227 and 478). `npm --prefix frontend test`: 138 passed, 0 failed, 0 skipped (before: 126). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded. No new packages.
- **Criteria:** the backend tests are in `MedicalRecordApiTests`, except the one for T3.
  - Save: `Assigned_veterinarian_records_the_medical_fields_which_staff_can_read`.
  - 409: `Saving_outside_InProgress_returns_409_and_changes_nothing` (seven statuses).
  - 403: `Saving_by_anyone_but_the_assigned_veterinarian_is_refused_and_changes_nothing` (another veterinarian, administrator, pet owner; anonymous gets 401).
  - T3: `TransitionApiTests.T3_returns_409_naming_what_is_missing_and_changes_nothing`, which now saves the diagnosis through the API.
  - Frontend: group `medical record` in `appointments.test.tsx`.
  - Locks: `Saving_waits_for_a_booking_of_the_same_veterinarian_in_progress` and `Saving_during_a_transition_out_of_InProgress_returns_409_and_changes_nothing` failed with the matching lock temporarily removed.
- **Manual checks:** at `http://localhost:5173`, as `admin@vetclinic.local`, book an appointment with the seeded veterinarian and check it in. As `vet@vetclinic.local`, see that the medical record is read-only, move it to In progress, fill in the form and save. Try the weight `0` and `4,5` and read the message. Move it to Ready and see that only line items are missing. Change a field without saving, move it to On hold and read the warning; Back keeps the text. Put it on hold and check that the record is read-only. As the administrator, check that it can be read but not changed. Not tried in a browser.
- **Decisions and deviations:**
  - Who asks is checked before the status, so another veterinarian gets 403 in every status. Both are checked before the input.
  - The weight has at most three decimal places and is at most 99999.999 kg, which is what the column of increment 9 holds. Each text has at most 10000 characters. `TASK.md` and the plan name no limits.
  - Saving locks the veterinarian after the appointment, because PostgreSQL can check the overlap constraint again on any change of the row.
  - Changing the status does not save the form. After a refused save the form stays with the entered text, also outside `InProgress`, until the user changes the status to one other than `InProgress`.
  - Changed after review, at the user's request: a status change that would lose unsaved changes in the medical record asks for confirmation first, in `ConfirmDialog`, or in `ReasonDialog` when a reason is needed too. Tests: `asks before a status change that would lose unsaved changes, and "Back" keeps them` and the three after it.
  - Changed after review, at the user's request: `GET /api/appointments` no longer returns or reads anamnesis, examination notes and diagnosis (`AppointmentSummary`, `AppointmentListItemResponse`). Test: `List_leaves_out_the_medical_texts_that_the_single_appointment_has`.
  - Text that is not a number is sent as weight 0, so that the server refuses it instead of removing the stored weight.
- **For later increments:**
  - Increments 15 and 16: call `appointment.CheckMedicalRecordAccess(actor)` after `LockAsync`. The mapping to 403 and 409 is private in `UpdateMedicalRecordHandler`; move it out when the second handler needs it. Its messages name the medical record. Use `canEditMedicalRecord` in the UI.
  - Increment 18: the appointment list, which can be filtered by pet, has the weight but not the diagnosis, so the pet history needs its own query.

## Increment 15: Line items and total

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Endpoints for the assigned veterinarian: `POST /api/appointments/{id}/line-items` (`{ serviceId, medicationId, quantity }`), `PUT .../line-items/{lineItemId}` (`{ quantity }`) and `DELETE .../line-items/{lineItemId}`. Each answers 200 with the appointment.
  - The single appointment has `lineItems` (`{ id, serviceId, medicationId, code, name, quantity, unitPrice, amount, performerId, performerName }`, in the order added) and `total`. The list has neither.
  - Domain: `LineItem` (`AmountOf`, `TotalOf`), `Quantity`, `Appointment.AddLineItem` and `ChangeQuantity`; `AuditAction.LineItemAdded`, `LineItemQuantityChanged`, `LineItemRemoved`.
  - Table `LineItems`, migration `AddLineItems`, with check constraints `CK_LineItems_ServiceOrMedication` and `CK_LineItems_Quantity`. The guard facts count the line items.
  - UI: section "Services and medications" on the page `/appointments/:id` (`LineItems`, `LineItemForm`). README updated. No new packages.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 257 passed, Integration 546 passed, 0 failed, 0 skipped (before: 237 and 507). `npm --prefix frontend test`: 143 passed, 0 failed, 0 skipped (before: 138). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded.
- **Criteria:** the backend tests are in `LineItemApiTests`.
  - Total and rules: `Items_of_150_00_and_twice_25_50_give_a_total_of_201_00_which_staff_can_read`, `Changing_the_price_list_leaves_unit_prices_and_total_unchanged`, `Inactive_item_returns_409_when_added_while_the_quantity_of_an_added_one_can_change`, `Invalid_quantity_returns_400_naming_it_when_adding_and_changing` (0, -1, 1.005 and others), `Line_amount_is_rounded_half_up` (15.00 and 0.13), `Total_adds_amounts_that_are_rounded_per_line` (0.26), `Changes_outside_InProgress_return_409_and_change_nothing` (seven statuses), `Changes_by_anyone_but_the_assigned_veterinarian_are_refused_and_change_nothing`, `Adding_changing_and_removing_are_each_recorded_with_old_and_new_value`.
  - Sale price and performer: `Medication_is_charged_at_the_sale_price_and_the_assigned_veterinarian_performs_both_kinds`.
  - Guards: `T3_succeeds_with_a_diagnosis_and_one_line_item_and_is_recorded`, `R2_returns_409_while_a_line_item_exists_and_succeeds_once_it_is_removed`.
  - Frontend: group `line items` in `appointments.test.tsx`, first test `adds an item with a fractional quantity, shows the total of the server and removes it`.
- **Manual checks:** at `http://localhost:5173`, as `admin@vetclinic.local`, add a service and a medication to the price list, book an appointment with the seeded veterinarian and check it in. As `vet@vetclinic.local`, move it to In progress, add the service and `1.5` of the medication, and check the total. Try the quantity `0` and `1.005` and read the message. Change a quantity and save. Remove an item (choose Back once first). Save a diagnosis and move it to Ready, and check that the items are read-only. As the administrator, read the items and the audit log. Not tried in a browser.
- **Decisions and deviations:**
  - The name and unit price of an item are copied when it is added (BR-9), and the audit texts use them, such as `Examination: 1 x 150.00`. The service code or medication SKU is still that of the price list now.
  - Adding answers 200 with the appointment, not 201, because a line item has no address of its own to read.
  - An unknown service or medication, or both or neither, returns 400; an inactive one 409; an unknown item, or one of another appointment, 404. Who asks and the status are checked before the input.
  - Saving the quantity that an item already has changes and records nothing.
  - The quantity is at most 9999999999.99, which is what the column holds. The same service or medication can be added more than once.
  - Removing an item asks for confirmation in the UI.
  - Line item commands lock the appointment only. They do not update its row, so the overlap constraint is not checked again and the veterinarian is not locked explicitly.
- **For later increments:**
  - `MedicalRecordRefusal.ThrowIfRefused` maps BR-6 to 403 and 409; increment 16 can use it.
  - Increment 16 counts prescriptions in `AppointmentStore.GetTransitionFactsAsync`.
  - Increment 17: `AppointmentDetails.Total` is the total. BR-12 belongs in `ChangeLineItemHandler` and `RemoveLineItemHandler`, after `LineItemChange.LockAsync`.
  - Increment 18: vaccinations are line items whose service has the category `Vaccination`.
- **Fixes after review (2026-12-27), asked for by the user:**
  - A refused line item change now says `Services and medications can be changed only while the appointment is in progress.` (403: `Only the assigned veterinarian may change services and medications.`). The status codes are unchanged. `MedicalRecordRefusal.ThrowIfRefused` still holds the mapping and takes the subject of the message; the rule stays in `Appointment.CheckMedicalRecordAccess`.
  - `LineItem.Name` is copied when the item is added. BR-9 in `TASK.md` and `PLAN.md` changed to match. Migration `AddLineItemName` gives existing items the name that the price list has when it runs.
  - New tests: `Item_keeps_the_name_it_was_added_with_when_the_price_list_renames_it` (Domain), `Renaming_in_the_price_list_leaves_the_names_of_added_items_and_their_audit_texts_unchanged`, `LineItemNameMigrationTests.Existing_items_get_the_name_of_their_service_or_medication`, and the case 0.50 x 25.55 = 12.78 in both rounding theories. The refusal tests now check the messages. The raw SQL insert in `Database_accepts_exactly_one_of_service_and_medication` got the new required column.
  - Checks: build 0 warnings and 0 errors, backend tests as above, frontend 143 passed, lint and build succeeded.

## Increment 16: Prescriptions

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Endpoints for the assigned veterinarian: `POST /api/appointments/{id}/prescriptions` (`{ medicationId, dosage, frequency, durationDays }`), `PUT .../prescriptions/{prescriptionId}` (`{ dosage, frequency, durationDays }`) and `DELETE .../prescriptions/{prescriptionId}`. Each answers 200 with the appointment.
  - The single appointment has `prescriptions` (`{ id, medicationId, medicationName, dosageForm, dosage, frequency, durationDays }`, in the order added). The list does not.
  - Domain: `Prescription`, `Appointment.AddPrescription` and `ChangePrescription`. Table `Prescriptions`, migration `AddPrescriptions`, with the check constraint `CK_Prescriptions_DurationDays`. The guard facts count the prescriptions.
  - UI: section "Prescriptions" on the page `/appointments/:id` (`Prescriptions`, `PrescriptionForm`, `PrescriptionInputs`). `useLineItemMutation` is renamed to `useRecordListMutation`, because both sections use it. README updated. No new packages.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 265 passed, Integration 576 passed, 0 failed, 0 skipped, twice in a row (before: 257 and 546). `npm --prefix frontend test`: 148 passed, 0 failed, 0 skipped (before: 143). `dotnet build --no-incremental`: 0 warnings, 0 errors. Frontend lint and build succeeded without warnings.
- **Criteria:** the backend tests are in `PrescriptionApiTests`.
  - Add, update, remove: `Assigned_veterinarian_adds_changes_and_removes_prescriptions_which_staff_can_read`.
  - 409 and 403: `Changes_outside_InProgress_return_409_and_change_nothing` (seven statuses), `Changes_by_anyone_but_the_assigned_veterinarian_are_refused_and_change_nothing`.
  - Inactive medication: `Inactive_medication_returns_409_and_adds_nothing`.
  - R2: `R2_returns_409_while_a_prescription_exists_and_succeeds_once_it_is_removed`. It failed with the prescription count temporarily set to zero.
  - Updates: `Update_that_names_another_inactive_medication_keeps_the_medication`, `Prescription_of_a_medication_deactivated_later_can_still_be_updated`.
  - Frontend: group `prescriptions` in `appointments.test.tsx`; lint and build succeeded.
  - Lock: `Adding_during_a_transition_out_of_InProgress_returns_409_and_adds_nothing` failed with the lock temporarily removed.
- **Manual checks:** at `http://localhost:5173`, as `admin@vetclinic.local`, add a medication to the price list, book an appointment with the seeded veterinarian and check it in. As `vet@vetclinic.local`, move it to In progress and add a prescription. Try an empty dosage and the duration `0` or `1.5` and read the messages. Edit the prescription, then remove it (choose Back once first). Add one again and check, as the administrator, that it can be read but not changed, and that moving the appointment back to Checked in is refused. Not tried in a browser.
- **Decisions and deviations:**
  - A prescription keeps a copy of the medication name and dosage form (BR-22, see the change below).
  - Dosage and frequency are required free text of at most 200 characters. The duration is a whole number of days above zero, with no upper limit of its own. `TASK.md` and the plan name no lengths.
  - A missing or unknown medication returns 400; an inactive one 409; an unknown prescription, or one of another appointment, 404. Who asks and the status are checked before the input.
  - Prescription changes are not audited (A4). The same medication can be prescribed more than once.
  - Prescription commands lock the appointment only, as line item commands do.
  - Editing and removing open a dialog in the UI. Text typed in the add form and not yet added is not guarded on a status change, as for line items.
- **For later increments:**
  - Increment 19: `AppointmentDetails.Prescriptions` is the read model; `AppointmentStore.FindDetailsAsync` fills it.
  - `AppointmentResponse` has `prescriptions` as its last field. `AppointmentAssert.SameInList` leaves it out.
- **Change after review (2026-12-27), decided by the user:** a prescription keeps the medication name and dosage form it was written with.
  - `Prescription.MedicationName` and `DosageForm` are copied when the prescription is added. An edit cannot change the medication (A20), so nothing copies them again. The API response fields are unchanged, so the frontend did not change.
  - BR-22 added to `TASK.md` and `PLAN.md`. Migration `AddPrescriptionMedication` gives existing prescriptions the name and dosage form that the price list has when it runs.
  - New tests: `Prescription_keeps_the_name_and_dosage_form_it_was_written_with` (Domain), `Later_medication_changes_do_not_affect_existing_prescriptions`, `PrescriptionMedicationMigrationTests.Existing_prescriptions_get_the_name_and_dosage_form_of_their_medication`.
  - Checks: build 0 warnings and 0 errors, Domain 266 passed, Integration 578 passed, 0 failed, 0 skipped, no pending model changes, frontend 148 passed, lint and build succeeded.

## Increment 17: Payments, balance and closing

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Endpoint for administrators: `POST /api/appointments/{id}/payments` (`{ amount }`, 200 with the appointment). No route changes or removes a payment.
  - The single appointment has `payments` (`{ id, amount, date, recordedById, recordedByName }`, in the order recorded), `balance` and `canRecordPayment` for the user who reads it. The list has none of them.
  - Domain: `Payment` (`IsValidAmount`, `BalanceOf`, `Covers`), `Appointment.RecordPayment` and `AcceptsPayments`; `AuditAction.PaymentRecorded`. Application: `RecordPaymentHandler`; BR-12 in `ChangeLineItemHandler` and `RemoveLineItemHandler`.
  - Table `Payments`, migration `AddPayments`, with the check constraint `CK_Payments_Amount`. The guard facts use the real balance.
  - UI: section "Payments" on the page `/appointments/:id` (`Payments`), with the balance and the payment form. Recording asks for confirmation (`ConfirmDialog`), shows the amount and says that a payment cannot be changed or deleted. `.claude/rules/ui.md` lists payments in its confirmation rule. README updated. No new packages.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 285 passed, Integration 603 passed, 0 failed, 0 skipped (before: 266 and 578). `dotnet build --no-incremental`: 0 warnings, 0 errors. No pending model changes. `npm --prefix frontend test`: 155 passed (before: 148); lint and build succeeded.
- **Criteria:** the backend tests are in `PaymentApiTests`.
  - AC-7: `After_100_00_of_201_00_the_balance_is_101_00_and_101_01_returns_409`.
  - T4: `T4_returns_409_while_something_is_owed_and_succeeds_once_the_balance_is_zero`, which goes on to `Closed`.
  - Other status 409: `Payment_in_another_status_returns_409_and_records_nothing` (seven statuses). Amount 0 400: `Invalid_amount_returns_400_naming_it_and_records_nothing`. Veterinarian 403: `Only_an_administrator_may_record_a_payment`.
  - Audit: `Payments_have_the_server_time_and_recorder_and_are_each_recorded_in_the_audit_log`.
  - BR-12: `After_R3_the_total_cannot_become_lower_than_the_amount_paid`.
  - AC-3, the whole path over the API: `Appointment_goes_from_Scheduled_to_Closed_with_a_payment_in_two_parts`.
  - Confirmation: `asks before recording a payment, and "Back" sends no request and keeps the amount` and `sends exactly one request when the payment is confirmed`.
  - Parallel: `Two_parallel_payments_that_together_exceed_the_balance_record_only_one` and `Payment_waits_for_a_payment_in_progress_and_counts_it`. Both failed three times out of three with `FOR UPDATE` temporarily removed.
  - Frontend: group `payments` in `appointments.test.tsx`.
  - UI path: the test `takes a ready appointment through payment, Paid and Closed`, a successful build, and the whole path from booking to `Closed` in headless Chrome with the seeded administrator and veterinarian, the API, the Vite server and a throwaway database, which was removed. The pet and the service were created through the API first.
- **Manual checks:** the path `Scheduled` to `Closed` with `admin@vetclinic.local` and `vet@vetclinic.local`, with a payment in two parts.
- **Decisions and deviations:**
  - A payment answers 200 with the appointment, not 201, as for line items.
  - The status is checked before the amount, so a wrong amount outside `Ready` returns 409.
  - `canRecordPayment` is true for an administrator while the appointment is `Ready` and the balance is above zero.
  - `recordedById` is the employee ID of the administrator.
  - BR-12 is checked when a quantity is changed and when an item is removed. Adding an item cannot lower the total.
  - After review, the user asked for the confirmation dialog. A refused payment closes it, and the message is shown by the form. Text that is not a number is sent without a confirmation, because it cannot record anything.
  - Payments have no database trigger against changes, unlike audit entries. No requirement asks for one.
  - `AppointmentApiTests` and `AppointmentAssert` got the three new response fields. No assertion was removed.
- **For later increments:**
  - Increment 19: `AppointmentDetails.Payments` and `Balance` are the read model; `AppointmentStore.FindDetailsAsync` fills them. `canRecordPayment` is false for a pet owner. The seeded closed appointment needs a payment equal to its total.

## Increment 18: Pet card history

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Endpoint for staff: `GET /api/pets/{id}/history`, also for a deleted pet; 404 for an unknown one. It returns `appointments` (`{ id, startTime, veterinarianId, veterinarianName, status, diagnosis }`, latest first), `weights` (`{ appointmentId, startTime, weight }`, earliest first) and `vaccinations` (`{ lineItemId, appointmentId, startTime, name, quantity }`, latest first). Not paginated.
  - Domain: `Appointment.CountsForPetCard`. Application: `GetPetHistoryHandler`, `PetHistory` and its three records, `IAppointmentStore.GetPetHistoryAsync`. No schema change and no migration.
  - UI: `features/pets/PetHistory` on the page `/pets/:id`, with the sections Appointments, Weight history and Vaccinations, each with links to the appointments and its own empty text. README updated. No new packages.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 285 passed, Integration 615 passed, 0 failed, 0 skipped (before: 285 and 603). `dotnet build --no-incremental`: 0 warnings, 0 errors. `npm --prefix frontend test`: 160 passed, 0 failed, 0 skipped (before: 155); lint and build succeeded.
- **Criteria:** the backend tests are in `PetHistoryApiTests`.
  - Vaccinations only: `Only_line_items_of_vaccination_services_are_listed_as_vaccinations_latest_first` (every service category and a medication).
  - Weights in date order: `Weight_history_holds_the_recorded_weights_in_date_order`.
  - Deleted pet: `Staff_get_the_history_of_a_soft_deleted_pet` (administrator and veterinarian, deleted through the API).
  - R2 and T9: `Weight_of_an_appointment_rolled_back_with_R2_and_cancelled_with_T9_leaves_the_history`.
  - Frontend: group `pet card history` in `pets.test.tsx` (three sections for both staff roles, empty state, failure and retry, deleted pet opened from its appointment).
  - With the cancelled filter and the category filter temporarily changed, three of the backend tests failed.
- **Manual checks:** at `http://localhost:5173`, as `admin@vetclinic.local`, create a service of the category vaccination and book and check in an appointment with the seeded veterinarian. As `vet@vetclinic.local`, move it to In progress, save a weight and a diagnosis, and add the vaccination. Open the pet from the appointment and check the three sections and their links. Finish, pay and close the appointment, delete the pet as the administrator, and open its card again from the appointment. Not tried in a browser.
- **Decisions and deviations:**
  - "Past appointments" is read as every appointment of the pet, so booked future and cancelled ones are listed too, each with its status. The plan names no date filter.
  - A cancelled appointment stays in the appointment list with any diagnosis it had before R2; only its weight and vaccinations are left out.
  - A vaccination is decided by the category the service has now, because line items copy the name and price only (BR-9). Changing a service's category therefore changes what past cards show.
- **For later increments:**
  - Increment 19: `GetPetHistoryHandler` also answers for a deleted pet. For a pet owner it must check ownership and answer 404 for a deleted pet (A14). The endpoint is in the staff group of `PetEndpoints`.
  - Increment 21: `PetHistory` links to `/appointments/:id`, which is a staff route.

## Increment 19: Pet owner read API

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Opened to `PetOwner`: `GET /api/owners` (their own record only), `GET /api/owners/{id}`, `GET /api/pets`, `GET /api/pets/{id}`, `GET /api/pets/{id}/history`, `GET /api/appointments` and `GET /api/appointments/{id}` (with line items, prescriptions and payments). No new routes. Everything else stays 403.
  - `ICurrentUser.OwnerId`, filled by the per-request account check. `Application/Auth/RecordAccess` (`OnlyOwnerId`, `MayRead`) limits the read handlers; `IAppointmentStore.IsOfOwnerAsync` and `AppointmentFilter.OwnerId` limit appointments to the owner's pets that are not deleted.
  - `canBeRescheduled` in appointment responses, also in the list, is now true only for an administrator while the status allows it (`AppointmentSummary.CanBeRescheduledBy`; the status rule stays in `Appointment.AllowsRescheduling`). Before, it was also true for veterinarians.
  - `Seeding/DevelopmentRecordSeeder` and `DevelopmentRecords` (fixed IDs): `Seeded Dog` of the seeded pet owner with a closed, paid appointment of 2026-01-15 (diagnosis, line item, prescription, payment, audit entries), service `SEED-EXAM`, medication `SEED-AMOX`, and `Seeded Second Owner` with `Seeded Cat`. README updated. No schema change, migration or new package.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 285 passed, Integration 628 passed, 0 failed, 0 skipped (before the increment: 285 and 615). `dotnet build --no-incremental`: 0 warnings, 0 errors. `npm --prefix frontend test`: 160 passed, 0 failed, 0 skipped; lint and build succeeded. The frontend was not changed.
- **Criteria:** the tests are in `PetOwnerReadApiTests`, except where named.
  - Own 200, other 404 with the body of a random ID (apart from `traceId`): `Owner_sees_only_their_own_profile_pets_appointments_prescriptions_and_payments` and `Another_owners_record_returns_the_same_404_as_an_unknown_id`.
  - Filters and writes: `Filters_that_name_records_of_another_owner_return_nothing`; `Pet_owner_cannot_create_change_or_delete_anything`, which sends a valid request to every mapped write endpoint and checks that nothing changed.
  - Other endpoints: `Pet_owner_cannot_use_staff_endpoints_the_audit_log_or_the_price_lists`.
  - Soft-deleted pet: `Owner_no_longer_reads_a_soft_deleted_pet_or_anything_of_it_while_staff_still_do`. It failed with the deleted pet filter temporarily removed. With the ownership limit temporarily removed, 11 tests failed.
  - Response fields: `Responses_to_a_pet_owner_have_only_the_reviewed_fields_and_nothing_of_another_owner`. A new field in any of these responses fails it.
  - `canBeRescheduled`: `Rescheduling_is_offered_only_to_a_user_who_may_reschedule` (administrator, veterinarian, pet owner).
  - Seed: `Seeded_pet_owner_reads_the_seeded_pet_and_its_closed_appointment_but_not_the_second_owners_pet`, `StartupTests.Starting_again_does_not_duplicate_the_seeded_records`. Also the API was started twice on a throwaway Compose database, which was removed: both times the seeded owner got the dog and its appointment with one prescription and payment, 404 for the cat, 403 for services, and the counts stayed the same.
- **Manual checks:** none
- **Decisions and deviations:**
  - Payments and prescriptions stay inside each appointment; there is no `GET /api/payments`. Decided by the user.
  - The own profile has no separate route: the owner list holds their record alone, which also gives its ID.
  - An owner receives the same response fields as staff. Purchase prices, audit data and other owners' records are not among them.
  - Tests that expected 403 for a pet owner on the opened reads now expect 404 for another owner's record and a list without it. `AppointmentApiTests.Booked_appointment_is_scheduled_by_the_current_administrator_and_read_by_staff` now expects `canBeRescheduled` to be false for the veterinarian.
  - `StartupTests.Starting_adds_the_owner_record_that_the_seeded_pet_owner_lacks` now builds the old database directly, because the seeded owner has a pet and can no longer be deleted.
  - The seeder adds its records to an existing development database too. It adds no pet when the seeded pet owner has no owner record or a deleted one.
- **Decision on response fields (by the user):** pet owners may see staff names, price list codes and IDs. These give no access, and `TASK.md` does not require a second response format. The responses stay as they are.
- **For later increments:**
  - Increment 21: there is no `GET /api/payments` (decided by the user). A "My payments" page takes the payments from each appointment (`GET /api/appointments`, then `GET /api/appointments/{id}`). The same holds for prescriptions.
  - A new read for pet owners needs `Policies.AnyRole`, a record check with `RecordAccess`, and an entry in `OwnerReads` and in the reviewed fields in `PetOwnerReadApiTests`.
  - Increment 21: the owner screens show names only, not codes or IDs.

## Increment 20: Employee deactivation

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - `POST /api/employees/{id}/deactivate` for administrators: no body, 200 with the employee response. 404 for an unknown ID; 409 for a veterinarian with an open appointment, for the last active administrator and for an employee who is already deactivated.
  - `Employee.Deactivate`, `DeactivateEmployeeHandler`, `IEmployeeStore.LockActiveAdministratorsAsync`, `IAppointmentStore.AnyOpenOfVeterinarianAsync`. No schema change, migration or new package.
  - UI: a Deactivate action with a confirmation for each active employee in the list (`features/employees/DeactivateAction`). README's current state updated.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 287 passed, Integration 649 passed, 0 failed, 0 skipped (before: 285 and 628). `dotnet build --no-incremental`: 0 warnings, 0 errors. `npm --prefix frontend test`: 163 passed, 0 failed, 0 skipped (before: 160); lint and build succeeded.
- **Criteria:** the backend tests are in `EmployeeDeactivationApiTests`, except where named.
  - Sign-in and token: `Deactivated_employee_cannot_sign_in_and_the_issued_token_returns_401` (veterinarian and administrator).
  - Assignment block: `Booking_or_rescheduling_to_a_deactivated_veterinarian_returns_409`.
  - Booking at the same moment: `Booking_or_rescheduling_waits_for_a_deactivation_in_progress_and_returns_409` (added in review; fails without the employee lock) and `Booking_and_deactivating_a_veterinarian_at_once_let_only_one_succeed`.
  - Refusals: `Veterinarian_with_an_open_appointment_returns_409_and_stays_active` (six statuses), `Veterinarian_with_only_closed_and_cancelled_appointments_is_deactivated`, `Last_active_administrator_returns_409_until_another_one_is_active`, `Only_an_administrator_may_deactivate_an_employee` (veterinarian, pet owner, anonymous). No delete route: `EmployeeApiTests.There_is_no_way_to_delete_an_employee`.
  - Parallel requests: `Two_administrators_deactivating_each_other_at_once_leave_one_active`. `Deactivating_an_administrator_waits_for_the_deactivation_of_another_in_progress` and `Deactivation_waits_for_a_booking_of_the_veterinarian_in_progress` failed with the matching lock temporarily removed.
  - UI: `employees.test.tsx`, `asks for confirmation and sends nothing when the administrator goes back`, `deactivates after the confirmation and shows the employee as deactivated`, `shows why the server refused and keeps the employee active`, and a successful build.
- **Manual checks:** sign in at `http://localhost:5173` as `admin@vetclinic.local`, open Employees, create a veterinarian, deactivate them (go back once first) and check that they cannot sign in; try to deactivate yourself while you are the only active administrator and read the message.
- **Decisions and deviations:**
  - Deactivating an already deactivated employee returns 409, as deleting a deleted record does (A19). `TASK.md` and the plan do not say.
  - An administrator may deactivate their own account when another administrator is active. Their token then stops working.
  - `PetOwnerReadApiTests.Pet_owner_cannot_create_change_or_delete_anything` has the new write endpoint in its list.
  - Each test of the last administrator uses a database of its own, because other tests add administrators to the shared one.
- **For later increments:** nothing

## Increment 21: Pet owner screens and release check

- **Date:** 2026-12-27
- **Result:** completed
- **Built:**
  - Pages of the pet owner in `frontend/src/features/portal`: `/my/profile`, `/my/pets`, `/my/pets/:id` (card and history), `/my/appointments` (paginated), `/my/appointments/:id` (booking data, medical record, line items without codes, prescriptions, payments and balance) and `/my/payments`. No backend or schema change and no new package.
  - Shared with the staff pages: `AppointmentFacts`, `AppointmentResults` and `PetFacts` (moved out of the staff pages), and `LoadedPet` and `LoadedAppointment`, which show a `notFound` element for a 404 when one is given.
  - `PlaceholderPage` removed, because every page of the navigation is built.
  - README: "What it does" in place of the current state, where to run the commands, `npm ci`, and the pages of the pet owner.
- **Tests:** `dotnet test backend/VetClinic.slnx`: Domain 287 passed, Integration 649 passed, 0 failed, 0 skipped (unchanged). `dotnet build`: 0 warnings, 0 errors. `npm --prefix frontend test`: 182 passed, 0 failed, 0 skipped (before: 163). Frontend lint and build succeeded.
- **Criteria:**
  - No edit controls and not-found page: `features/portal/portal.test.tsx`, among them `the appointment page shows the record, prescriptions and payments without any control` and `%s, which answers 404, shows the not-found page`.
  - Seeded pet owner in the UI: headless Chrome against the API and the Vite server with a new database. Signed in as `owner@vetclinic.local`: My pets listed `Seeded Dog` only; its page, its appointment, My appointments, My payments and My profile showed the seeded data without form fields or edit actions; `/my/pets/<Seeded Cat>` and `/pets/<Seeded Cat>` showed Page not found; no script errors.
  - Clean checkout: the files of `git ls-files -co --exclude-standard` copied to a temporary folder (working tree, not a clone of a commit), `.env` created from `.env.example` and exported, then backend build and tests (287 and 649), `npm ci`, frontend build, lint and tests (182) all passed, and database, API and UI started as the README says. `COMPOSE_PROJECT_NAME` was set so that the existing local database was not used; that database and its containers were then removed. A clone of the pushed commit was checked later, see Final verification.
- **Manual checks:** at `http://localhost:5173`, sign in as `owner@vetclinic.local`, open the four pages of the navigation, the seeded pet and its appointment, and check that nothing can be changed. Open `/my/pets/5eed0000-0000-4000-8000-000000000004` and read Page not found.
- **Decisions and deviations:**
  - The pages of the pet owner have their own addresses under `/my`. The staff addresses still show Page not found to a pet owner.
  - There is no list of payments in the API, so My payments reads every page of the appointments list and then each appointment (decided in increment 19). The number of requests grows with the number of appointments.
  - Prescriptions have no page of their own; they are on the page of their appointment, as the navigation of increment 3 has no entry for them.
  - The owner pages show names of staff, but no price list codes or IDs.
  - `npm --prefix frontend ci` in the README, so that a fresh checkout gets the locked versions and `package-lock.json` is not rewritten.
- **For later increments:** nothing, this was the last one.

## Final verification

- **Date:** 2026-12-27
- **Commit:** `eda8e36`, cloned from `origin/implementation` into a temporary folder.
- **Result:** AC-1 to AC-14 and BR-1 to BR-22 met. Nothing from "Out of scope" was found, and no secrets in the git history.
- **Tests:** backend 936 passed (Domain 287, Integration 649), frontend 182 passed, 0 failed, 0 skipped. Backend build: 0 warnings, 0 errors. Frontend build and lint succeeded.
- **Running application:** 134 of 134 scripted HTTP checks passed. The main flows were also driven by script in headless Chrome.
- **Notes:**
  - The README was followed with one addition: `COMPOSE_PROJECT_NAME`, so that the existing local database was not used.
  - That no code outside the state machine decides about transitions (BR-1) has no test; a search of the code found the status set only through `Appointment.ChangeStatus`.
  - Not tried in the browser: rescheduling, the edit forms, price list deactivation, creating an owner login, editing and removing prescriptions, and removing line items.
  - The known limitations are listed in the README.

## Frontend redesign, step 1 of 2

- **Date:** 2026-12-27
- **Result:** completed
- **Built:** appearance and layout only, for sign-in, the app layout, the appointments list, the appointment page and the booking and reschedule forms. Theme values are in `frontend/src/index.css`, shared components in `frontend/src/shared/ui`. New on screen: "Clear filters" and a display-only progress line. No backend or API change.
- **Dependencies:** `lucide-react` for the icons of the navigation and buttons; `@fontsource-variable/inter` for a self-hosted variable font. Both were asked for with the redesign.
- **Affects other pages:** they use the same fields, buttons and date format, but their own layout is left for step 2.
- **Tests:** `npm --prefix frontend test`: 194 passed (before: 182). Lint and build succeeded.

## UI redesign

- **Date:** 2026-12-27
- **Result:** completed (step 2 of 2)
- **Built:** appearance and layout only, for the owner, pet, employee, service and medication pages, all create and edit forms, the pet owner pages, and the not-found, no-access, empty and error states. Theme and shared components of step 1; new shared ones are `FormCard`, `FieldGroup`, `Facts`, `Badge` and `ActiveBadge`. No backend, API or permission change and no new package.
- **Visible changes beyond layout:** the badge says "Inactive" in place of "Deactivated"; the pet page shows the age, calculated in the browser from the date of birth and the clinic date; weight history is shown newest first, by reversing the order of the server; a 403 on loading is headed "No access".
- **Tests:** `npm --prefix frontend test`: 200 passed (before: 194). `dotnet test backend/VetClinic.slnx`: Domain 287, Integration 649 passed. Frontend lint and build succeeded.
- **Test changes:** `catalog.test.tsx` and `employees.test.tsx` expect "Inactive", the new badge text. `pets.test.tsx` expects the weights newest first. New `shared/clinicTime.test.ts` for the age.
- **Checked in the browser:** headless Chrome with a temporary database, every page at 375, 1280 and 1440 px: no horizontal overflow and no script errors. The no-access and error states were produced by replacing the API response. Keyboard use and contrast were checked afterwards, see the next line.
- **Accessibility check:** axe (installed outside the project) found no violations on the pages and open states of each role at 375 and 1440 px. A scripted keyboard walk found the focus lost after saving, confirming, searching, choosing a pet, changing page and following a link of the phone menu; fixed with `shared/useKeepFocus`, and `ConfirmDialog` scrolls the focused control back into view. Frontend tests after that: 203 passed, with three new ones in `useKeepFocus.test.tsx` and one more expectation in `App.test.tsx`; lint and build succeeded. No screen reader was tried.
- **Not done:** the list of pets has no create button, because a pet is added on the page of its owner and a button on the list would need a new way to choose the owner.
