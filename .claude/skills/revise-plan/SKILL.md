---
name: revise-plan
description: Update context/PLAN.md to resolve the findings in context/PLAN_REVIEW.md by launching the planner agent.
disable-model-invocation: true
---

1. Check that `TASK.md`, `context/PLAN.md` and `context/PLAN_REVIEW.md` exist. If one is missing, report it and stop.
2. Launch the `planner` agent in **revise** mode. Pass on these extra instructions from the user, if there are any: $ARGUMENTS
3. Report what was done with each finding: fixed, or rejected with the reason.
4. Suggest running `/review-plan` again if the verdict was `REVISE BEFORE IMPLEMENTATION`.
