# Plan Review

Date: 2026-12-22
Verdict: REVISE BEFORE IMPLEMENTATION

## Summary
The order of increments works and the plan's description of the current state matches the repository. Two critical problems block implementation: employee deactivation (BR-20, AC-14) is not planned and is explicitly excluded, and line item quantity is defined against BR-10.

## Findings
| ID | Severity | Location | Issue | Suggested fix |
|----|----------|----------|-------|---------------|
| F1 | Critical | A2; Increments 2, 4, 9; Requirements coverage | BR-20 and AC-14 are not planned. A2 says employees cannot be deactivated because no requirement covers it, and Increment 4 excludes deactivation. `TASK.md` requires it. The `Employee` active flag (`TASK.md` section 3) is also missing from Increment 2. | Remove that part of A2. Add the active flag, and plan in an increment or a new one after 9 (it needs appointments): deactivate with no delete; sign-in fails; existing tokens get 401; no assignment to new appointments, including on reschedule; 409 for a veterinarian with appointments not `Closed` or `Cancelled` and for the last active administrator; UI and tests. Update dependencies and the coverage table. |
| F2 | Critical | A9; Increment 15 (In scope, Completion criteria) | Quantity is planned as a whole number. BR-10 allows up to two decimal places and requires each line amount to be rounded half up to two places. Neither the decimal quantity nor the rounding is planned or tested. | Delete A9. In Increment 15, store quantity with two decimals, reject zero, negative and three-decimal values with 400, round each line amount half up (away from zero) before summing, and add tests for a fractional quantity and a midpoint case such as 0.50 x 0.25 = 0.13. |
| F3 | Minor | A1; Increment 5 (In scope, Completion criteria) | "Optional login creation for an owner" does not say whether it happens only when the owner is created or also later, or what a duplicate email returns. No completion criterion tests it. | State when a login can be added and add criteria: an owner created with a login can sign in, and a duplicate email returns 409. |
| F4 | Minor | Increment 13 (In scope, Completion criteria) | Scope says a deleted owner cannot sign in or use an existing token, but the criteria test only sign-in. | Add a test that a token issued before deletion returns 401. |
| F5 | Minor | Increment 10 (In scope) | The date range filter does not say whether its bounds are inclusive or how local calendar dates from the UI map to UTC start times. | State, for example, that the UI sends UTC instants for local day boundaries and the API filters `from <= start < to`. |

## Coverage gaps
| Requirement | Problem |
|-------------|---------|
| BR-20 | No increment covers it; A2 and Increment 4 exclude deactivation (F1). |
| AC-14 | No increment covers it (F1). |
| BR-10 | Increments 7, 15 and 17 claim it, but decimal quantities are contradicted and half-up line rounding is absent (F2). |
