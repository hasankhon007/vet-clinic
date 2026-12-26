---
description: Implement one increment from context/PLAN.md with the implementation agent
argument-hint: <increment number>
disable-model-invocation: true
---

Implement increment **$ARGUMENTS** from `context/PLAN.md`.

## Check first

Check these in order. If one fails, explain why and stop without launching the agent.

1. The argument is one whole number. If it is missing or names several increments, ask for exactly one.
2. `TASK.md`, `context/PLAN.md`, `context/PROGRESS.md` and `.claude/agents/implementation.md` exist.
3. The increment exists, and its status is the same in the summary table and in its own section.
4. Its status is `pending`:
   - `completed`: stop.
   - `in_progress` or `blocked`: show the latest entry in `context/PROGRESS.md` and the uncommitted changes, then ask whether to resume. Continue only after a clear yes, and skip check 6.
5. Every increment it depends on is `completed`. List any that are not.
6. `git status` shows no uncommitted changes. If it does, ask the user to review and commit them first.

## Launch

Launch the `implementation` agent with the increment number and title. When resuming, also pass the latest progress entry and the user's instructions. Do not implement anything yourself. Wait for it to finish.

## Verify the result

Do not rely only on the agent's report.

1. Run `git status` and `git diff --stat`. Check that the changes fit the increment, and that `TASK.md` and `.claude/` are unchanged.
2. If the agent reports success, run the build and the tests again for each side that changed.
3. Check that `PLAN.md` and `PROGRESS.md` agree with those results. If a check fails, say so clearly, set the increment back to `in_progress` and stop.

## Report

Give the user:

- the result and the test counts from your own run
- the main changed files, and the two or three places that most need human review
- deviations, assumptions or blockers
- how to try the new behaviour by hand, if it can be seen

Do not commit, and do not start another increment. Remind the user to review the diff.
