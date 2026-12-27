---
paths:
  - "src/CvCare.Desktop/**/*.cs"
---

# The window

CushtyUI: `Render()` describes the window from state, `[Command]` methods change state. The full call reference is in the package: `docs/cushtyui.md` under the NuGet cache's `cushtyui` folder. Look a call up there; don't guess it.

- A feature is a folder with its `Page`. What two features share goes in `Components`.
- A page holds what is on screen. What the app knows lives in `Workspace`; rules live in the domain. If a page works something out, ask whether a test should be able to reach it.
- Pages know ports, never adapters.
- `Render()` does no work: no I/O, no key lookups, no string built each time (pass `Text($"...")` itself). Read once in a command and keep it in a field.
- Every element made in a loop has an `id:` from its data, not its index, unless the list can't change.
- Colours come from `Colors`, sizes from the theme, card spacing from `AsPanel()`.
- A `[Command] async void` catches `StorageException` and says so in a toast. Progress from other threads comes in through `Post`.
- `CushtyUI.Role` is a screen reader's role. For the domain's, `using Role = CvCare.Domain.Profiles.Role;`.
- Words are for someone looking for a job, not for a developer: what happened and what to do next.
- A page is done when `check` and `sweep` find nothing and you have looked at a picture of it.
