# Architecture

```mermaid
flowchart LR
  Desktop["Desktop<br/>pages, composition"] --> Application["Application<br/>pipeline, workspace, ports"]
  Application --> Domain["Domain<br/>facts, CVs, claim checker"]
  Infrastructure["Infrastructure<br/>Claude, files, keys"] --> Application
  Desktop -. "Composition.cs only" .-> Infrastructure
```

Dependencies point towards the domain. The part that must be right, deciding whether a sentence is true, is the part that depends on nothing: no network, no files, no clock, no AI.

## The map

```
src/
  CvCare.Domain/            what is true
    Common/                 ids and periods
    Profiles/               what the candidate says about themselves
    Evidence/               the profile as facts that can be cited
    Jobs/                   an advert and what it asks for
    Grounding/              does this claim stand on these facts?
    Tailoring/              a CV, each line with its evidence
    Applications/           a job gone after, and where it stands
  CvCare.Application/       what the app does
    Ai/                     the one thing asked of an AI provider
    Tailoring/              CvTailor, and in Stages/ one class a stage
      Stages/Assets/        each stage's prompt (.md) and answer schema (.json)
    Ports/                  what the app needs from outside: stores and keys
    Export/                 draft layout, the print plan, Markdown and constrained template generation
    Import/                 a reviewable profile from a CV or a description, an advert from screenshots
    Workspace.cs            the user's data in memory, in step with the disk
  CvCare.Infrastructure/    how it's done
    Anthropic/              the Messages API
    Chat/                   Microsoft.Extensions.AI and Chat Completions
    SignIn/                 ChatGPT browser grant, token verification, streaming Responses
    Import/                 PDFium, Word XML and guarded HTTPS retrieval
    Paper/                  CushtyUI font metrics and shaping, print layout and PDFium export
    Pdf/                    shared PDFium lifecycle for imports and exports
    Storage/                versioned documents and authenticated encryption
    Security/               Windows Credential Manager, macOS Keychain and Linux Secret Service
    Updates/                public GitHub releases, package selection, verification and opening
  CvCare.Desktop/           what is seen
    Profile/ Studio/ Tailoring/ Templates/ Applications/ Settings/     a folder a feature
    Components/             what features share
    Updates/                update checks, notification state and download progress
    Composition.cs          the one place that picks adapters
tests/CvCare.Tests/         mirrors src/, plus Architecture/ and Support/
eng/drive.cs                runs the app with made-up data and a stand-in for Claude
eng/installer.cs            creates native packages and checksums for the build host
samples/                    the made-up data
```

## The ideas it rests on

**A profile is a set of facts.** Each role, achievement, qualification and skill has an id. A claim cites ids, so whether it is backed up is a question code can answer. A saved CV keeps the text of what it cited, and so still explains itself after the profile has changed.

**Outcomes are values.** What can be expected to go wrong is a case of a `union` (`TailoringResult`, `ModelReply`, `ClaimVerdict`), and the compiler won't let a caller forget one. Exceptions are for cancellation, bugs and storage.

**The AI is behind one method.** `ILanguageModel.AskAsync` takes instructions, input, perhaps pictures, a schema and an effort, and gives JSON or a failure. Another provider is another adapter; the pipeline and the checks don't change.

**Local storage** uses a versioned JSON document inside each encrypted envelope. The profile,
preferences and each application have separate files. Preferences hold the general draft and
templates. An application keeps its immutable checked CV, a snapshot of its template
and an optional editable edition together. A template records style, section order and
sidebar placement. Older applications without a layout use the current default.
Writes use an adjacent temporary file and atomic replacement. See [decision 7](decisions/0007-local-encryption.md).

**Rules are enforced, not remembered.** File length, layering, modern C#, AOT safety and schema shape each fail the build or a test. `AGENTS.md` and `.claude/rules/` hold only what a machine can't check.

## Manual discovery

Discover uses a separate `IWebResearch` port. Claude receives an editable search and career focus.
The adapter joins citation URLs to web tool sources and ignores free-form model prose.
Only an explicit review fetches an advert through the guarded reader. Local term comparisons
are suggestions. A reviewed advert enters the regular tailoring form and has no authority to add facts.
Saved excerpts and dismissed identities are preferences. No worker runs outside the desktop app.

## Threads

The window and `Workspace` belong to the app's thread. Up to three CVs are tailored side by side, each a pipeline of its own that works on up to four roles at once. They touch nothing shared: each role writes its own slot of an array. Progress comes back through `Post`.
