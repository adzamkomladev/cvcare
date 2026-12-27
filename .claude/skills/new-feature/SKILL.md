---
description: Adds a feature to CvCare in the right places and order - domain, use case, port and adapter, page, tests. Use when adding a capability such as PDF export, importing a CV, or a new page.
argument-hint: "[the feature]"
---

Add: $ARGUMENTS

1. **Place it.** Say in a sentence what the user can do afterwards. Read `docs/architecture.md`, and check `docs/roadmap.md` for decisions already made about it. If it needs a package, a new project or a new port, write the decision record first (`docs/decisions/`, in the form of the others) and show the user.
2. **Domain.** What is newly true? Records, a `union` or a `closed` type, and rules as pure methods, with their tests. Many features need nothing here.
3. **Application.** The use case, in a folder named for what it is about. Anything from outside comes through a port worded in the app's terms, not the adapter's.
4. **Infrastructure.** The adapter, if there is a port, tested against the real thing where that's cheap.
5. **Desktop.** A folder with its `Page`, wired in `Composition.cs` and `CvCareApp.cs`.
6. **See it work.** One test through `HeadlessHost` for the main way through, then `/drive` it and look.
7. Update `docs/architecture.md` if the map changed and take the item off `docs/roadmap.md`. Finish with `/check`.

Stop at what was asked for. An option, an abstraction or a setting that nothing needs yet goes on the roadmap or nowhere.
