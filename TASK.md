# TASK: Veterinary Clinic

## 1. Description

A web application that replaces a veterinary clinic's paper cards and Excel sheets. It keeps the medical history of each pet and moves every appointment through a controlled lifecycle, from booking to closing.

The application serves one clinic at one location.

## 2. Roles

| Role | Can do |
|------|--------|
| Administrator | Manage owners, pets, employees, services and medications. Book, check in, cancel and close appointments. Record payments. Roll back statuses. Read the audit log. |
| Veterinarian | Read all owners, pets and appointments. Work on appointments assigned to them: examination, diagnosis, line items, prescriptions. |
| Pet owner | Read their own profile, pets, appointments, prescriptions and payments. Cannot change anything. |

## 3. Domain model

| Entity | Main fields |
|--------|-------------|
| Owner | full name, phone, email (optional), linked user account (optional) |
| Pet | owner, name, species (dog, cat, other), breed, sex, date of birth, coloring, chip number (optional) |
| Employee | full name, role, specialization (veterinarians only), linked user account, active flag |
| Service | code, name, category (examination, vaccination, diagnostics, surgery, other), duration, price, active flag |
| Medication | SKU, name, dosage form, purchase price, sale price, active flag |
| Appointment | pet, assigned veterinarian, responsible administrator, start time, duration, complaint, anamnesis, examination notes, pet weight, diagnosis, status |
| LineItem | appointment, service or medication, quantity, unit price, performer |
| Prescription | appointment, medication, dosage, frequency, course duration in days |
| Payment | appointment, amount, date, recorded by |
| AuditEntry | appointment, user, time, action, old value, new value, reason |

## 4. Main user flows

1. **Register a client.** The administrator searches by phone, finds no match, then creates the owner and their pet.
2. **Book.** The administrator chooses a pet, a veterinarian, a start time and a duration, and enters the complaint.
3. **Check in.** The pet arrives and the administrator checks it in.
4. **Examine and treat.** The veterinarian starts the appointment, records the weight, anamnesis, notes and diagnosis, and adds services, medications and prescriptions. They can put the appointment on hold while waiting for results.
5. **Pay and close.** The veterinarian marks the appointment ready. The administrator records one or more payments, marks it paid and closes it.
6. **Review history.** Staff open a pet card to see past appointments, diagnoses, weights and vaccinations. A pet owner signs in and sees the same history for their own pets.

## 5. Appointment lifecycle

```mermaid
stateDiagram-v2
    [*] --> Scheduled
    Scheduled --> CheckedIn: T1
    CheckedIn --> InProgress: T2
    InProgress --> Ready: T3
    Ready --> Paid: T4
    Paid --> Closed: T5
    InProgress --> OnHold: T6
    OnHold --> InProgress: T7
    Scheduled --> Cancelled: T8
    CheckedIn --> Cancelled: T9
    CheckedIn --> Scheduled: R1
    InProgress --> CheckedIn: R2
    Ready --> InProgress: R3
    Paid --> Ready: R4
    Closed --> [*]
    Cancelled --> [*]
```

| Edge | From | To | Who | Guard |
|------|------|----|-----|-------|
| T1 | Scheduled | CheckedIn | Administrator | none |
| T2 | CheckedIn | InProgress | Assigned veterinarian | none |
| T3 | InProgress | Ready | Assigned veterinarian | Diagnosis is filled in and there is at least one line item |
| T4 | Ready | Paid | Administrator | Balance is zero |
| T5 | Paid | Closed | Administrator | none |
| T6 | InProgress | OnHold | Assigned veterinarian | Reason is given |
| T7 | OnHold | InProgress | Assigned veterinarian | none |
| T8 | Scheduled | Cancelled | Administrator | Reason is given |
| T9 | CheckedIn | Cancelled | Administrator | Reason is given |
| R1 | CheckedIn | Scheduled | Administrator | Reason is given |
| R2 | InProgress | CheckedIn | Administrator | Reason is given; no line items or prescriptions exist |
| R3 | Ready | InProgress | Administrator | Reason is given |
| R4 | Paid | Ready | Administrator | Reason is given |

Any transition not in this table is rejected. `Closed` and `Cancelled` are terminal.

## 6. Business rules

**Lifecycle and audit**

- **BR-1** All transition rules live in one state machine component in the Domain project. No other code decides whether a transition is allowed.
- **BR-2** Every status change, line item change and payment creates an audit entry with the user, time, old value and new value, plus the reason where one is required.
- **BR-3** Audit entries cannot be edited or deleted.

**Scheduling**

- **BR-4** A veterinarian cannot have two overlapping appointments. Cancelled appointments do not count. An appointment may start exactly when another ends.
- **BR-5** An appointment cannot be booked in the past. The default duration is 30 minutes. The time, duration and veterinarian can be changed only while the appointment is `Scheduled`.

**Medical record**

- **BR-6** Medical fields, line items and prescriptions can be changed only while the appointment is `InProgress`, and only by the assigned veterinarian.
- **BR-7** The pet card shows vaccinations as the line items whose service category is vaccination, and weight history from appointment weights.
- **BR-22** A prescription keeps the medication name and dosage form it was written with. Later medication changes do not affect it.

**Money**

- **BR-8** Total = sum of quantity × unit price over all line items. Balance = total − sum of payments. The backend calculates both.
- **BR-9** The name and unit price are copied from the price list when the item is added. Later price list changes do not affect existing items.
- **BR-10** Quantity is greater than zero and may have up to two decimal places. Each line amount is rounded half up to two decimal places. Money is stored as a decimal with two places, in one currency.
- **BR-11** Payments are accepted only in `Ready`, must be greater than zero and cannot exceed the balance.
- **BR-12** After a rollback to `InProgress`, a line item change that would make the total lower than the amount already paid is rejected.

**Clients and records**

- **BR-13** An owner's phone number is required and unique among active owners. It is stored in international format.
- **BR-14** A chip number, if given, is unique among active pets.
- **BR-15** Owners and pets are soft-deleted. Their past appointments stay readable by staff.
- **BR-16** An owner or pet with an appointment that is not `Closed` or `Cancelled` cannot be deleted. Deleting an owner also soft-deletes their pets.
- **BR-17** Services and medications are deactivated, not deleted. Inactive ones cannot be added to appointments.
- **BR-21** A pet's date of birth cannot be later than today in the clinic time zone.

**Access**

- **BR-18** The backend enforces every permission. Hiding a button in the UI is not enough.
- **BR-19** A pet owner who requests another owner's data receives 404, so the response does not reveal that the record exists.
- **BR-20** Employees are deactivated, not deleted. A deactivated employee cannot sign in, their existing tokens stop working, and they cannot be assigned to new appointments. A veterinarian with appointments that are not `Closed` or `Cancelled`, and the last active administrator, cannot be deactivated.

## 7. Technology constraints

**Backend**

- .NET 10, ASP.NET Core Web API, REST with JSON
- Clean Architecture: WebApi → Infrastructure → Application → Domain. Domain has no external dependencies.
- PostgreSQL with EF Core migrations
- JWT authentication and role-based authorization
- Errors returned as `application/problem+json`: 400 validation, 401, 403, 404, 409 for a rejected transition or a conflict
- Times stored in UTC
- Database indexes on owner phone, chip number and pet name

**Frontend**

- React, TypeScript, Vite, Tailwind CSS
- TanStack Query for server state

**Testing and tooling**

- xUnit for unit tests; integration tests run against real PostgreSQL through Testcontainers
- Vitest and React Testing Library for the frontend
- Docker Compose for the local PostgreSQL database
- Secrets come from environment variables and are never committed

## 8. Acceptance criteria

- **AC-1** The backend and frontend build, and all tests pass, on a clean checkout by following the README.
- **AC-2** A user can sign in as each of the three roles using seeded development accounts.
- **AC-3** The full path `Scheduled → CheckedIn → InProgress → Ready → Paid → Closed` works in the UI.
- **AC-4** Every edge in section 5 has a test for success and a test for each guard. A test covering all pairs of statuses confirms that unlisted transitions return 409.
- **AC-5** Moving to `Paid` with a non-zero balance returns 409 and leaves the status unchanged.
- **AC-6** A rollback by a veterinarian returns 403. A rollback by an administrator without a reason returns 400. With a reason, it succeeds and appears in the audit log.
- **AC-7** Two items, 1 × 150.00 and 2 × 25.50, give a total of 201.00. After a payment of 100.00 the balance is 101.00, and a payment of 101.01 is rejected.
- **AC-8** Changing a price in the price list does not change the total of an existing appointment.
- **AC-9** Booking a veterinarian for an overlapping time returns 409. Booking back to back succeeds. Two simultaneous requests for the same slot create only one appointment.
- **AC-10** Search finds owners by full name or phone and pets by name or chip number. Name search is partial and ignores case.
- **AC-11** The appointments table filters by status, date range, veterinarian and pet, and is paginated.
- **AC-12** A pet owner sees only their own data. A request for another owner's pet returns 404.
- **AC-13** After a pet is soft-deleted, it disappears from lists and search, but staff can still open its past appointments.
- **AC-14** After an employee is deactivated, signing in fails and a request with their existing token returns 401.

## 9. Out of scope

- Online payments, refunds, discounts, taxes and printed invoices
- Medication stock levels and purchasing
- File uploads: photos, scans and test results
- Email or SMS notifications and vaccination reminders
- Online booking and self-registration by pet owners
- Veterinarian working hours and shift planning
- Employee pay rates and payroll
- Several clinics or locations
- Restoring soft-deleted records
- Mobile application, multiple languages and production deployment
