---
description: Runs CvCare's full check - build, tests, formatting and the headless window sweep - and reports what failed. Use before calling a piece of work done, before a commit, or when asked whether everything is all right.
---

Run these from the repository root. Build first; the other three don't depend on each other, so run them at the same time.

1. `dotnet build`
2. `dotnet test --no-build`
3. `dotnet format --verify-no-changes --no-restore`
4. `dotnet run eng/drive.cs -- "check; sweep; click \"Tailor a CV\" tab; check; click \"Applications\" tab; check; click \"Settings\" tab; check"`

Fix what fails at its cause and run that step again. Don't loosen a rule, skip a test or change what one expects to get past it; if a rule or test is wrong, say so and say why.

Report each step as passed or failed, with the first real error of a failure. If you left something out, say that.
