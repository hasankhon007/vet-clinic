---
name: create-plan
description: Create the implementation plan in context/PLAN.md from TASK.md by launching the planner agent.
disable-model-invocation: true
---

1. Check that `TASK.md` exists in the repository root and has a description, user flows, business rules, technology constraints, acceptance criteria and out-of-scope features. If the file or a section is missing, report what is missing and stop.
2. If `context/PLAN.md` already exists, ask whether to replace it. Suggest `/revise-plan` if `context/PLAN_REVIEW.md` also exists. Continue only after confirmation.
3. Launch the `planner` agent in **create** mode. If a replacement was confirmed, tell the agent that it may overwrite the plan. Do not write the plan yourself.
4. Check that `context/PLAN.md` exists and that every increment has a status, goal, dependencies and completion criteria. Report anything missing.
5. Pass on the planner's summary and assumptions. Remind the user to read the plan themselves, then suggest `/review-plan`.
