> Reviewed the plan of 2026-12-22 as it was before the changes for these findings, so before the increments were renumbered and BR-21 and BR-22 were added.

# Plan Review

Date: 2026-12-22
Verdict: READY WITH MINOR CHANGES

## Summary
Every `BR-*`, `AC-*`, `T*` and `R*` is covered by an increment, dependencies point to earlier increments, and nothing out of scope is planned. The description of the current state matches the repository. The findings are small gaps in completion criteria and edge-case behaviour.

## Findings
| ID | Severity | Location | Issue | Suggested fix |
|----|----------|----------|-------|---------------|
| F1 | Minor | Increments 4, 5, 6, 7, 10 (Completion criteria) | Behaviour in scope has no criterion: updating employees, owners, pets and price list items, reactivating price list items, and the reschedule form. A duplicate phone, chip number, code or SKU introduced by an update is not checked either. | Add an update test to each of increments 4 to 7, including the uniqueness conflict where one applies, a reactivation test to 7, and a reschedule form test to 10. |
| F2 | Minor | Increment 9 (In scope, Completion criteria) | The validations "positive duration" and "the assignee is a veterinarian" are not tested. A6 applies the past-time rule to rescheduling, but "a past start returns 400" does not say it covers reschedule. | Add criteria for a zero or negative duration, a non-veterinarian assignee and rescheduling into the past. |
| F3 | Minor | Increments 15 and 18 (Completion criteria) | No test shows that a medication line item takes the sale price and not the purchase price, or that the performer is the assigned veterinarian (A10). No test shows that a cancelled appointment contributes no weight, which can happen after R2 then T9. | Add these three checks. |
| F4 | Minor | Increment 13 (In scope) | Deleted records are removed from lists, search and pickers, but the plan does not say what a direct API call does, such as creating a pet for a deleted owner or updating a deleted record. The first would leave an active pet under a deleted owner. | State that these calls are rejected, with the status code, and add a test. |
| F5 | Minor | Increment 16 (In scope) | Inactive medications cannot be "added", but updating a prescription could switch it to an inactive medication, against BR-17. | State whether an update can change the medication. If it can, reject a switch to an inactive one and test it. |
| F6 | Minor | Increment 19 (In scope); A14 | A14 hides soft-deleted pets from their owner, but does not say whether that pet's past appointments, prescriptions and payments stay in the owner's lists or return 404. | State the rule and add a test. |
| F7 | Minor | Increments 19 (In scope) and 20 (Completion criteria) | Seed data gives a pet to the second owner only. The check that the seeded pet owner "sees only their own pets" passes with an empty list unless a pet is added by hand. | Also seed a pet, ideally with an appointment, for the seeded pet owner. |
| F8 | Minor | Increment 1 (In scope, Completion criteria) | Configuration comes from environment variables and `.env.example` lists them, but `dotnet run` does not read `.env`. The run criterion omits how the variables are set. | State how local variables reach the API (for example, export them from `.env` in the shell, as documented in the README) and include that step in the criterion. |
| F9 | Minor | Increments 20 and 21 (Depends on) | Increment 20 finalises the README "for the whole application" and runs the clean-checkout check for AC-1, but increment 21 comes after it. | Make increment 20 depend on 21 and renumber so that deactivation comes first. |

## Coverage gaps
| Requirement | Problem |
|-------------|---------|
| None | Every requirement has an increment with scope and completion criteria. The BR-17 edge case on prescription updates is F5. |
