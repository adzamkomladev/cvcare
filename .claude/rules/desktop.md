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
- The window is a desk (`Shades.Quiet`) with one sheet on it, the page. The chrome stays quiet so that the page stands out: no boxes round groups, no rules between them, no icon in a coloured tile. Space and a heading do that.
- A page extends `SectionPage` and is built from its parts: `Header` with the page's buttons in its using, `Bar` for its tabs, `Body` for what scrolls, `Panel` for a named part, `FoldHead` for what folds, `Empty` when there is nothing to show yet.
- The app opens filling the screen, so look at a page at 1920 wide too. A page keeps to the middle of a wide window; one with a CV beside it overrides `Wide` and takes it all.
- Tabs and options have one look, in `Strips`: `CurrentUi.TabStrip(...)` round `Tab`s, `CurrentUi.Options(...)` round `Segment`s. Change it there or not at all.
- A share of something is a `Ring` (`Rings`): the numbers in its middle, in words in its label, and what makes them up beside it. It counts what is there, or shows how much of the advert a CV answers (`MatchScore`), which code works out from checked evidence. It never asks for more than there is to say.
- Motion is in `Moves`, and it says something: where a page came from, what was picked, what became what. The library springs and fades the rest by itself. `ReducedMotion` turns off whatever repeats.
- The look is in `Look`, from the brand kit in `docs/brand`: `Palette` has every colour, radius and shadow for light and dark, `Faces` the two typefaces, `Brand` the logo, `Symbols` the icons, drawn at one stroke width. A page's name is `.AsTitle()`, a part's `.AsHeading()`. People read the name as "CV Care". Pages take colours from `Colors` and `Colors.App<Shades>()`, never from a number.
- One primary button a page. The accent is for that, what is picked, and how far something has got; a fill of it anywhere else is too much.
- The app draws its own title bar (`CvCareApp.TopBar.cs`). A new section or a thing people would look for goes in its search too, in `Find`.
- An icon beside its own words has `role: Role.Decoration`; a button with only an icon has a `label:` and a `Tooltip`.
- Below a certain width what sits side by side stacks and a table becomes cards. Look at 1280, 800 and 420 wide, in light and in dark.
- A `[Command] async void` catches `StorageException` and says so in a toast. Progress from other threads comes in through `Post`.
- `CushtyUI.Role` is a screen reader's role. For the domain's, `using Role = CvCare.Domain.Profiles.Role;`.
- Words are for someone looking for a job, not for a developer: what happened and what to do next.
- A page is done when `check` and `sweep` find nothing and you have looked at a picture of it.
