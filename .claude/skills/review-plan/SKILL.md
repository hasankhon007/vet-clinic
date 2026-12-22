---
name: review-plan
description: Compare context/PLAN.md with TASK.md, record the issues in context/PLAN_REVIEW.md and give a verdict.
disable-model-invocation: true
context: fork
agent: general-purpose
---

Review the implementation plan as an independent evaluator. Write only `context/PLAN_REVIEW.md`. Do not edit the plan, `TASK.md` or any code.

1. Read `TASK.md` and `context/PLAN.md`. If either is missing, report it and stop. Inspect the repository to confirm the plan's description of the current state.
2. Do your own coverage check. For each `BR-*`, `AC-*`, `T*` and `R*` in `TASK.md`, find the increment whose scope and completion criteria really cover it. Do not rely on the plan's own coverage table.
3. Check each of these:
   - **Scope:** nothing from the out-of-scope section is planned, and nothing is added without a requirement.
   - **Order:** every dependency points to an earlier increment, and no increment uses something not yet built.
   - **Size:** each increment has one concern and fits one merge request.
   - **Testability:** completion criteria can be checked, and tests come with the behaviour.
   - **Assumptions:** they are stated and do not contradict `TASK.md`.
   - **Independence:** an implementer could start each increment without asking what it means.
4. Give each issue a severity:
   - **Critical:** a requirement is missing or contradicted, or the order cannot work.
   - **Major:** an increment cannot be implemented or verified as written.
   - **Minor:** a clarity or consistency problem.
5. Choose the verdict:
   - `READY`: no findings.
   - `READY WITH MINOR CHANGES`: minor findings only.
   - `REVISE BEFORE IMPLEMENTATION`: at least one critical or major finding.
6. Write `context/PLAN_REVIEW.md`, replacing any earlier review:

```markdown
# Plan Review

Date: <date>
Verdict: <verdict>

## Summary
<Two or three sentences.>

## Findings
| ID | Severity | Location | Issue | Suggested fix |
|----|----------|----------|-------|---------------|

## Coverage gaps
| Requirement | Problem |
|-------------|---------|
```

Report only real issues, each with its location in the plan. Do not invent findings to fill the table. Finish by replying with the verdict and the number of findings at each severity.
