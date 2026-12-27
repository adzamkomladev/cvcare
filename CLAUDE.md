@AGENTS.md

## In Claude Code

- Rules for the kind of file you're in load by themselves from `.claude/rules/`. For a file you only change through a shell, read its rule first.
- Hooks: after an edit, `after-edit.cs` checks the file; before you finish, `before-stop.cs` builds and tests if the code changed. Fix what they report; don't work around them.
- `/check` is the full check, `/drive` uses the app as a person would, `/new-feature` and `/new-stage` are the ways to add things, `/publish` makes the native build.
- After a change to grounding, prompts or stages, have the `grounding-auditor` agent try to get a false claim through. After a change that adds a project, port or dependency, have `architecture-reviewer` look.
