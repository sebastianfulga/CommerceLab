---
name: feature
description: Orchestrates a feature through development, review and testing using the project agents. Use for work spanning several files or layers, or when the user asks for the full pipeline.
argument-hint: "<what to build>"
---

Feature: $ARGUMENTS

You coordinate. Each agent starts with no knowledge of this conversation, so brief it fully.

1. **Plan.** Read the code involved. Write down the goal, the files, and how you will know it works. Ask the user only about choices that change the design.
2. **Develop.** Give `feature-developer` that brief.
3. **Review and test.** Then run `code-reviewer` and `test-engineer` in parallel on the result.
4. **Fix.** Send blockers and failing tests back to `feature-developer`, then repeat step 3 on the fix. After two rounds, stop and tell the user what is still open.
5. **Verify.** Run `dotnet build` and `dotnet test` yourself and read `git diff`.
6. **Report.** What changed, test totals, open findings, what was not verified. Leave committing to the user.

Run only one agent that writes to `src/` at a time.
