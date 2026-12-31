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

## Job discovery

Discover asks `IProviders.ResearchFor` for an `IWebResearch` adapter. The provider picker
uses the same labels and saved connections as tailoring. ChatGPT reuses the signed-in
account's renewable grant. OpenAI API requests use a separate key. Neither falls back to
the other. Both require a completed Responses web tool call and a cited HTTPS URL for each
result. Responses text is labelled as an AI summary. Claude matches citations to web tool
sources. Only explicit review fetches an advert through the guarded reader. Local comparisons
use profile evidence and never add facts. Tailoring still checks claims independently.

A `SearchSpec` captures the reviewed criteria, CV source, provider, model and any Claude
gateway. Editing the CV never silently expands a saved request. File import extracts a focus
locally. The original file and path stay out of the saved search. Refinement extends a
copy of the query. Similar searches send reference keywords and exclude the original link
locally. Employer watches reuse the same scheduler, then check for whole employer names.

`JobSignals` reads explicit closing dates and possible skill terms. A reviewed page replaces
the excerpt during the session. After restart, saved jobs use the latest usable requirement
excerpts even if a subsequent fetch failed. `JobComparison` checks visible CV terms,
counts recurring gaps across distinct URLs and orders results without contacting the provider.
Dismissals affect other listings only after the user selects a term to deprioritise.

The desktop window schedules checks on its own clock while a plan is enabled. `SearchSession`
serialises searches, reserves an automatic attempt in preferences before contacting a provider
and cancels work on disposal. A late check never catches up in a loop. A daily cap applies per
plan in UTC. A missing key or exhausted quota pauses schedules for the affected connection.
A storage failure blocks automatic work for the session. Restored backups and readable
preferences imported into protected storage cannot activate schedules on their own.

Preferences hold at most 25 plans, 50 runs, 100 inbox entries and 500 recent identities.
Saved jobs, linked applications and dismissed links also participate in deduplication.
No system task is installed.

A search result carries the original search name, plan ID where available, CV source and
discovery time. Reviewing an advert carries that context into the individual tailoring run.
Only the advert text goes to the job reader. Clearing or replacing the URL drops the link to the
search. The authenticated application summary exposes the normalised vacancy identity and
next reminder for local lookups. Discover can resolve multiple applications per URL without
loading full documents. Listing titles alone never establish identity.

Saved links retain their individual identities. A user-confirmed group has one preferred
source and a shared archive state. A submitted application on any source suppresses the
group's deadline reminder. Applications and outcome attribution stay tied to the original URL.
Suggestions require the same employer and role plus a matching reference, or a matching
location and two substantial shared requirements from reviewed pages without references.
The 100 synthetic pairs exercise 30 reposts and 70 distinct roles. They yield 20 suggestions,
10 missed reposts and no false matches. This fixture measures the rules on those cases only.

`AdvertBatch` is manual, sequential and capped at five pages. It saves each completed
reading through the workspace, checking the saved object again before replacement. It
uses the existing credential-free reader and never follows redirects. A failed attempt has
its own state and timestamp. The latest comparable reading, previous different reading,
pending date with its quote and the user's accepted deadline are separate. Preferences
and backup validation enforce source grouping and a 4 MiB serialized check budget.

`VacancyTerms` holds up to twelve pieces of evidence per job with quotes of at most 240
characters each. The condition budget is a separate 4 MiB across the saved list. Structured
employment metadata is labelled separately and does not enter the tailoring prompt.
Corrections are local. A changed advert invalidates the reviewed checklist. A different
draft ID or update time invalidates the review of that application version.

`JobAssessment` compares checked evidence with a selected profile and visible CV terms.
Conflicts between sources require review. A correction on the preferred source wins.
Missing and incomparable figures stay unknown. `PreferenceAssessment` reuses parsed pay
figures only within a ranking pass. The release workload measures assessment and ordering
on 100, 1,000 and 5,000 synthetic jobs, plus preparation of a four-job comparison.

Only explicitly selected rules enter `SearchSpec.SharedConditions`. The text is frozen
when saved. `ShortlistReview` is a separate, manual, single-attempt model request for
one to four jobs. Its closed schema accepts one field ID and verbatim excerpt per job.
The app validates membership, completeness and uniqueness and applies local priority
rules for expired roles and conflicts. Results stay in the current view. Neither the
model nor the ranking code can change candidate facts or application status.

`ChangeBrief` compares selected requirement excerpts, optionally including terms already
in both the advert and selected CV. It accepts up to three exact current excerpts and
checks each earlier quote and term against the submitted fields. All explanatory text
comes from the app. No tool calls, application changes or CV edits occur in this path.

Status changes are recorded as they happen. Existing applications have no invented history.
Confirming a sent version stores a separate CV document, including the layout. The editable
draft can change independently. Follow-ups use local calendar days. The attention list is
rebuilt when the date, application summaries or saved vacancies change. The release workload
checks the list and a full inbox against 1,000 synthetic applications and exercises backup.

## Threads

The window and `Workspace` belong to the app's thread. Up to three CVs are tailored side by side, each a pipeline of its own that works on up to four roles at once. They touch nothing shared: each role writes its own slot of an array. Progress comes back through `Post`.
