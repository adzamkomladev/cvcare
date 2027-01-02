<picture>
  <source media="(prefers-color-scheme: dark)" srcset="src/CvCare.Desktop/Assets/cv-care-wordmark-dark.svg">
  <img alt="CV Care" width="260" src="src/CvCare.Desktop/Assets/cv-care-wordmark.svg">
</picture>

# CvCare

Build a general CV offline or tailor one to a job in a native C# desktop app for Windows, macOS or Linux.
CV Care checks AI-written lines against your profile before they reach your CV.
Each application keeps a separate draft and the original checked CV.

[Download CV Care](https://github.com/adzamkomladev/cvcare/releases/latest) · [Install](#install) · [Screenshots](#screenshots) · [Try the sample](#try-the-sample)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/match-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/match-light.png">
  <img alt="CV Care compares a platform engineering job with Ada’s CV. Kubernetes is covered and Terraform is missing." src="docs/screenshots/match-light.png">
</picture>

In this sample, Ada’s experience covers Kubernetes. Open [Kept out](docs/screenshots/README.md#see-what-stayed-out)
to see why CV Care rejected a claim that she led a Terraform migration.

## Install

Open [Releases](https://github.com/adzamkomladev/cvcare/releases/latest) and
expand **Assets**. Choose one file for your computer. Each includes the app,
PDF library and fonts. You can start offline without .NET or an AI account.

| Computer | Filename ends in | Installation |
|---|---|---|
| Windows x64 | `win-x64.msi` | Double-click the installer, then open **CV Care** from Start. |
| Mac with Apple silicon | `osx-arm64.dmg` | Open the disk image and drag **CV Care** to Applications. |
| Intel Mac | `osx-x64.dmg` | Open the disk image and drag **CV Care** to Applications. |
| Debian or Ubuntu | `linux-x64.deb` or `linux-arm64.deb` | Open the file with your software installer or use `sudo apt install ./<filename>` with the downloaded filename. |
| Other glibc Linux desktops | `linux-x64.tar.gz` or `linux-arm64.tar.gz` | Extract the archive, keep its files together and run `./cvcare/CvCare`. |

On Linux, `uname -m` reports `x86_64` for x64 and `aarch64` for arm64. Use a
Wayland or X11 desktop with graphics drivers, glibc 2.34 or later, OpenSSL 3,
`secret-tool` and an unlocked Secret Service keyring.

The MSI is unsigned. The Mac app has an ad hoc signature and has not been
notarized by Apple. Windows and macOS may warn or prevent opening the app.
Only install a build you trust. The matching `.sha256` file lets you check
your download for corruption.

Close the app before upgrading. Windows installs under `%LOCALAPPDATA%\Programs\CvCare`
for the current user. Remove it through **Settings → Apps → Installed apps**.
Uninstalling leaves your saved documents and system credentials intact.

## Screenshots

| General CV · Light mode | Discover · Dark mode |
| --- | --- |
| [![Experience editor beside the live CV preview](docs/screenshots/editor-light.png)](docs/screenshots/editor-light.png) | [![Discover listings sorted by closing date](docs/screenshots/discover-dark.png)](docs/screenshots/discover-dark.png) |
| Edit an achievement and check the printed page as you type. | Find roles near Leeds, compare CVs and review the original advert. |

| Interview practice · Dark mode | Outcomes · Light mode |
| --- | --- |
| [![Compare an answer with the original facts](docs/screenshots/practice-dark.png)](docs/screenshots/practice-dark.png) | [![Recorded outcomes by search and CV sent](docs/screenshots/outcomes-light.png)](docs/screenshots/outcomes-light.png) |

**[Explore all thirteen screens in light and dark mode](docs/screenshots/README.md)**

Follow the [sample profile](samples/profile.json) through template selection, job search,
evidence checks and interview notes. The vacancies and AI responses are fictional.

## Update CV Care

If your version has no **App updates** section in Settings, install the
[latest release](https://github.com/adzamkomladev/cvcare/releases/latest) once to get it.
CV Care checks for stable releases at startup and every hour while open.
In **Settings → App updates**, switch off **Check automatically** to stop these
requests. **Check for updates** works at any time, including after choosing **Later**.
Checks contact GitHub without sending your CV, profile, AI credentials or installed version.
The sample workspace skips update checks.

When a new version appears, choose **View update → Download update**.
CV Care selects the package for your operating system and CPU. Linux users
keep their existing format (Debian package or portable archive). The download
goes to a temporary folder. CV Care checks its size and SHA-256 against the
GitHub release and verifies the file again before opening it. These checks
detect corruption and rely on the security of the GitHub release.

Save your work, open the verified file from CV Care, then close CV Care
and follow the [installation steps](#install) for your system. Relaunch the
app to use the new version. If your desktop has no handler for the file,
use **Copy file path** to locate it.

## Try the sample

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), then run

```
dotnet build
dotnet test --no-build
dotnet run eng/drive.cs -- --window
```

The sample uses Ada Example and disposable files in `artifacts/drive`. In Settings,
select **Anthropic** and apply the change to exercise the Claude stand-in. Paste an advert mentioning
Kubernetes and Terraform. The report shows the evidence and an unsupported claim.
The other remote models and browser login are disabled in the sample.

## Work with a CV

1. **Profile** accepts manual entries, pasted text, or a dropped PDF, DOCX, TXT or MD file.
   Choose **Import CV → Prefill for review**, then check each tab against **View source**.
   Work dates can come first or follow the title. Use month and year for both endpoints,
   or “Present” for a current role. Check **More** for work entries with ambiguous dates.
   **Write with AI** sorts a few sentences about your work into a profile instead. It keeps
   only what your words say, and nothing is saved until you do.
   Import reads visible text, so check links that appear as labels. Scans need OCR elsewhere.
   Put multiple profile URLs in **Website**, separated by spaces or middle dots.
   **Save** replaces the profile. **Discard** restores the saved version.
   Add languages and custom sections as individual facts. A complete profile opens
   as an overview. Use **Edit details** for contact information and the summary, or
   use the pencil beside a section to change its entries.
2. **General CV** opens a separate draft with a live paper preview. Click any words to edit
   them. Point at an entry to move or hide it. Save the draft to resume later. Reset pulls in the current
   profile, or the original snapshot when editing an application.
   To show brand icons, enter profile links such as `github.com/ada` and `linkedin.com/in/ada`
   in **Contact** and select **Show social icons**. The same option is available under
   **Design → Layout** and saves with a template. Addresses stay visible and searchable.
3. **Templates** previews Classic, Modern, Technical, Executive, Compact, Graduate,
   Editorial and Portfolio using the same layout as PDF export. Browse with your
   tailored CV, your profile or a sample if the profile is empty. Choose **Use for
   tailoring** for one application or **Set as default** for future drafts.
   **Open designer** opens the current CV editor. Adjust the layout under **Design**
   and the section order and sidebar under **Content**. Save up to 50 named templates.
   Only layout choices are reused. Export a selectable A4 or Letter PDF, or copy Markdown.
4. **Tailor a CV** accepts pasted text or a public HTTPS job link. **Fetch advert**
   contacts the site from your device, even in offline matching mode. Review and edit
   the imported text before tailoring. Paste the description if a page redirects,
   lists several jobs, needs a login or relies on JavaScript. Optional job title and
   company fields label the application. Check skills locally and add only ones you have.
   Choose **AI provider**, model, **AI effort**, **Level of detail** and **CV template**
   for this application. **Set up** opens Settings for credentials and provider defaults.
   With an AI provider, use **Review what will be sent** to exclude facts for this run.
   Add, paste or drop pictures, review the list, then choose **Send screenshots** to read
   the advert. Each job you add gets a run of its own. Three are made at a time, and you can
   review one while others finish.
   The options beside **Re-tailor CV** adjust the provider, effort and detail for the next run.
   Use **Auto** for models that don't support an explicit effort setting.
   The percentage is how much of the advert the CV answers, must-haves counting double.
   In **Match**, use **Add evidence** under a missing or partial match. Choose a role
   or **Additional experience** and write one example per line. **Save** keeps each
   one in your profile. When you have filled the gaps you want, press **Re-tailor CV** once. **Put this first** tells the
   writer what to lead with without adding anything to the profile. **Change template**
   restyles the checked result locally without another model request.
5. **Applications** keeps the advert, status, notes, applied date, original CV and any
   saved edits. Select a job and use **Edit and export** to change its draft. **Revise CV**
   opens the same advert in Tailor a CV. The saved layout stays with the application
   even if the template is removed. Saving a new result keeps the previous application
   intact. **New application** clears the job fields and restores the default provider and layout.
6. **Settings** combines the default provider, model and CV template under **Apply settings**.
   Previously applied model IDs and custom endpoints are remembered per provider.
   **Store key**, confirmed key removal and theme changes take effect immediately.
   The sidebar shows the running version. **Your data** includes the storage path
   and **Copy version**, which includes the Debug or Release build type.

## Discover jobs

Choose **Discover → AI provider**. CV Care uses the same provider settings as **Tailor a CV**.
Selecting a provider here leaves your default alone. Only providers with a web search adapter
appear in Discover.

- **ChatGPT** uses your existing sign-in. Under **Provider settings → OpenAI → ChatGPT account**,
  continue in your browser, allow plan usage, choose a listed model and apply settings.
  You don't need an API key. [Account eligibility and tool support](https://developers.openai.com/siwc/token-sharing-open-source/errors-and-recovery)
  vary. A rejected search shows an error and never switches to API billing.
- **OpenAI (API key)** and **Claude** use their respective keys and charge for searches and
  model usage. Choose a model that supports web search. A custom Claude gateway must support
  the Messages API and web search. Check your provider's current rates.

### Find jobs now

1. Choose your career profile, a saved general CV or a tailored CV from Applications.
   **Use saved edits** switches from the checked version to your saved edits when available.
   You can also **Choose file** or drop a PDF, DOCX, TXT or Markdown CV. CV Care reads it
   locally and leaves your profile unchanged.
2. Describe the job and review **Career focus**. CV Care suggests relevant roles and skills.
   Remove anything private. Your search, follow-ups and career focus go to the provider,
   along with any conditions, employer or reference keywords you explicitly include. The provider
   may send terms to a web search engine. The CV file itself stays on your device.
3. Select **Find jobs**. Each request asks for up to eight vacancies and at most three searches.
   ChatGPT uses the plan's tool limits. Paid API requests also set a three-call limit.
   Cancelling stops the request locally. Usage may already count.
4. Open **Search details** to check the CV, provider, model and reported usage.
   Check the links, especially for AI summaries. Vacancies may have closed. The comparison
   highlights shared terms in the selected CV. It cannot establish proficiency.
5. **Review advert** contacts the listed site from your device. Check the text before opening
   it in **Tailor a CV**. If retrieval fails, open the source and paste the advert.
   CV Care never applies for you.

### Explore and refine

Open **Find roles** beside the search prompt to switch the search type.

- **Explore careers** asks the same provider to find different roles that use skills from
  your chosen CV. You can still specify locations, working patterns and other constraints.
- **Watch employer** filters results to listings that mention the employer by name. Check
  the source to confirm who is hiring. Choose **Save search** to set a schedule. In **Saved
  searches**, use **Employer watches only** to manage the watchlist.
- **Refine search** accepts a follow-up such as “keep Leeds but include remote roles”.
  **Search again** sends the original criteria and your follow-ups as a new request.
  Your saved search stays unchanged.
- **More → Find similar** opens an editable draft based on reference keywords from one vacancy.
  The original link stays local to exclude that vacancy. Check the keywords and CV before
  selecting **Find jobs**.

### Prioritise the results

**Rank against** starts with the CV you searched with. Switch to your profile, a general CV,
a tailored version, saved edits or a local file to rerank the same results. **In profile only**
flags words worth reviewing before tailoring. Switching here leaves the search unchanged.
An inbox or saved list with multiple CVs starts with your profile. Each new listing names
its original search and CV source. If a file is unavailable, the saved career focus can stand
in until you choose the file again.

**Recommended** uses shared terms, closing dates within seven days and preferences
you set after dismissing jobs. You can also sort by shared terms, closing date or original order.
Dates require a labelled day, month and year. Check dates against the advert. When a saved
job's date changes, CV Care asks which date to keep.

- **More → Compare CVs** lists overlapping terms, starting with your
  profile and any general CV. Add tailored CVs and their saved edits, choose a file, or
  drop one while the comparison is open. File comparisons use locally extracted profile
  terms. Reopening a saved file search uses its saved focus until you supply the file again.
- **Skills & preferences** lists possible gaps mentioned in at least two different vacancies
  in the current results, inbox or saved jobs. Restrict it to adverts reviewed this session
  for a closer look. Shared terms and possible gaps are prompts for review.
- **More → Dismiss** hides an unsaved job. Optionally select a suggested term to lower similar jobs in
  Recommended. **Undo** restores the listing and reverses that choice. Remove learned terms
  under **Skills & preferences**. CV Care remembers up to 20 terms locally.

Comparisons, sorting and gap counts make no additional provider requests.

### Choose what matters to you

In **Discover → Job preferences**, create a profile such as “International remote”.
Choose **Required** for a deal-breaker, **Preferred** for a benefit and **Avoid** for
something to rank lower. For example, require remote work and eligibility from Ghana,
prefer a permanent contract and avoid weekend shifts. You can keep up to 20 profiles
with 32 conditions each and link a profile to a saved CV or career profile.

Preferences stay local by default. **Choose what to share** adds only the conditions
you check to the search request. A saved search keeps a copy of the approved text.
Editing or deleting a profile leaves that copy intact. To change what the provider
receives, edit the saved search itself. Switching provider clears the draft selection.

Select **Best for me** to prioritise currently open roles, fewer required conflicts,
confirmed conditions and required CV terms. Preferences, desirable terms and deadlines
help order similar jobs. Use **Hide conflicts** to hide explicit required conflicts.
A missing detail stays visible. A remote job alone doesn't establish where you can work.

For a minimum salary, enter a currency, amount and period, such as `USD 60000/year`.
The app compares monthly with yearly pay and uses a different currency only with a
manual rate such as `GBP USD 1.25`. A range that straddles your minimum, an ambiguous
dollar sign or hourly pay against an annual minimum needs confirmation.

### Compare saved jobs

1. Save interesting jobs and **Check jobs** to capture source wording. Use
   **Saved jobs → Compare jobs** to choose two to four roles. Linked sources count once.
2. Change **Rank against** or the preference profile to compare the same jobs again.
   **Differences only** shortens the table. **Prefer** marks your first choice for this
   comparison. Selection and first choice last only for this comparison.
3. **Inspect** a role, or open **More → Why this ranking?** from the list. In **Overview**,
   check the source and correct details. Your corrections take priority until reset.
   **Requirements** distinguishes evidence in the selected CV from terms found only in
   your career profile. Flag irrelevant lines or review the gaps yourself.
4. **Preparation** shows outstanding checks, linked drafts and recorded submissions.
   Reviewing a draft applies to that version only. It never submits an application.
5. Optionally choose **Review with AI** for one role or the comparison. Review the
   excerpts and connection first. Personal evidence and preferences start unchecked.
   **Send once** uses one model request and may count against your plan or API bill.
   CV Care checks each returned quote against the selected text and supplies the
   follow-up questions locally. The review never edits a CV or runs a web search.

[See the comparison in light and dark mode](docs/screenshots/README.md#compare-saved-jobs).

### Check saved jobs

In **Discover → Saved jobs**, select **Check jobs**. Review the URLs, choose up to five and
select **Check selected**. CV Care reads one public HTTPS page at a time from this device.
Each site sees a direct request. No CV or AI request is sent. **Stop checking** keeps finished
readings. There is no scheduled recheck, including for jobs found through a saved search.

- Filter by **Needs review** and open **View details**. Check the source wording and choose
  which date to keep. Until then, the earlier upcoming date can appear in your reminders.
  A missing date, a blocked page or a redirect cannot erase an existing deadline or prove
  that a vacancy closed. Use **More → Check history → Paste advert** to compare locally.
  Include the title and employer. Always confirm dates and availability on the employer's site.
- When a requirement changes, select the CV under **Rank against** and open **What changed
  for my CV?**. Review the provider, model, excerpts and any matching terms. Untick anything
  private. **Send once** makes one optional request using your existing provider, including
  ChatGPT when configured. Plan limits or token charges may apply. Only verified selections
  from the preview appear in the response. The review leaves your CV and applications unchanged.
- Use **More → Manage sources** to compare two saved listings, link them or keep them separate.
  Possible matches are suggestions. You can link reposts manually, change the preferred
  source, unlink and undo a separation. Linking preserves the original URLs, searches, CV
  sources and applications. The group counts once in saved jobs and deadline reminders.
- **More → Archive** moves the job and its linked sources out of your active list. Choose
  **Archived → Restore** to bring them back. **More → Clear check history** removes the
  saved readings for a source while keeping its current deadline.

CV Care keeps two short readings per saved link, the latest attempt and pending date evidence
on this device. Checks and job conditions each have a separate 4 MiB budget across saved
jobs. Both are included in backups. English wording,
date-only deadlines and simple pages work best. Sign-in pages, ambiguous dates and
JavaScript-only listings may need manual review. [See the light and dark examples](docs/screenshots/README.md#check-a-saved-job).

### From search to follow-up

1. Review a vacancy and save your tailored CV to **Applications**. **Advert** shows the link
   and search that found it. Use **Details** to add a public HTTPS link to an older application.
   Replacing or clearing the link removes the original search attribution.
2. When the same link returns, choose **Resume draft** or **Open application** in Discover.
   If an employer reused the link, review the advert and choose **Start a separate application**.
   Use **Manage sources** in Saved jobs to link different URLs for the same job.
3. After applying yourself, set **Status → Applied**. In **Progress**, confirm the checked CV
   or saved edits to keep a separate read-only copy of its text and layout. **Another CV**
   and **Unsure** keep only your choice. Exporting never records a submission. **Details** lets
   you correct the applied date. Status history starts with changes CV Care has observed.
4. Under **Next step**, choose a follow-up or interview and enter a date as `YYYY-MM-DD`.
   **Applications → Needs attention** includes drafts, overdue reminders and the next seven
   days of reminders and saved closing dates. Choose **View progress** to reschedule or mark
   a reminder done. Rejected and withdrawn applications clear their reminder.

These records stay on your device and in your backups. No reminder sends an email, contacts
an AI provider or runs after exit. [See the Progress tab](docs/screenshots/README.md#record-a-follow-up).

### Prepare for interview

In **Applications**, open a job and choose **Progress → Prepare for interview**. You can also
start from an interview reminder in **Needs attention**. The [brief](docs/screenshots/README.md#prepare-for-interview)
starts with the confirmed sent copy. Choose the checked CV, saved edits or just the advert
instead. If the sent version is unknown, choose a substitute explicitly. You can practise
before applying without changing status.

- **Start offline** gives you five questions for a recruiter screen, technical round or
  behavioural interview. Speak aloud or type. **Show evidence** compares visible CV wording,
  original facts and any current profile match. Edited lines can lose their evidence link.
  The checks can flag changes in ownership and measurements, but cannot establish the
  accuracy of an answer. The recap lets you revisit a topic and suggests two questions to ask.
- **Preview AI questions** and **Review this answer** are optional. Use an existing ChatGPT
  sign-in, Claude, OpenAI API, Gemini, Ollama or a compatible model that accepts structured
  replies. Check the provider, model and editable text before choosing **Send once**.
  Clear an excerpt to omit it or keep just an exact phrase. Look for sensitive details
  inside free text. Reviews share one answer, its question and the selected context.
- A session allows four attempts including retries, with at most three answer reviews.
  Cancelling may still use provider credit. If a request fails you can continue offline.
  Coaching is advice. It cannot change your CV, profile, sent copy or status.
- CV Care records no audio. Answers stay in memory unless you choose **Save practice notes**.
  One sheet per application holds questions and typed answers up to 32 KiB. Open **View
  practice notes** to read or remove them. Existing backup files keep their own copies.
  Reminders are a separate choice in **Progress**.

### Review outcomes

Open **Applications → Outcomes**. The default view counts applications dated in the last
90 days. Filter by period, saved search name, employer or current status. Select a search
or the total to open its applications. **Review search** opens an existing plan for editing.
Opening it leaves the schedule alone and makes no search request.

Each dated, non-draft application counts once. Recorded interviews and offers still count
after rejection and can overlap. Reminders alone add nothing. Check the separate list for
missing dates. Older records may lack milestones or a confirmed CV. **Read older records**
fills gaps in older listings locally for the session. Outcomes never go to a provider.

### Save a search

**Save search** stores the name, reviewed criteria, CV selection, provider and model.
Future CV edits do not change the saved text. Use **Edit** to update it.

The default is **Manual only**. To opt in, choose **When CV Care opens**, an interval such as
**Every 4 hours**, or **Daily**, set an automatic run limit and select **Save and enable**.
A due search may run immediately. Schedules work on any tab while CV Care is open. Closing
the app cancels the request. No service runs after exit. A missed interval leads to at most
one run per search when you return. While a schedule is enabled, the CV Care tray icon
lets you bring the window forward or open Discover. Its menu shows how many new jobs
are in your inbox. On Linux, the icon needs a desktop that supports tray icons.

- **Saved searches** lets you run, pause, edit or delete up to 25 searches. Each daily limit
  counts automatic attempts for that search and resets at midnight UTC. Manual runs are extra.
  A successful manual run resets the interval. The limit controls attempts, not spending.
- **Inbox** keeps up to 100 new matches from saved searches. Discover filters out tracked links,
  saved jobs, the last 500 dismissed links and recent duplicates. Save a job to keep it.
- **History** lists the last 50 completed or failed attempts with usage when available.
  Signing out of ChatGPT pauses its schedules. If access expires or credit runs out, resume the
  paused searches after resolving it.

These details live in encrypted preferences and travel with backups. Restored schedules
start paused. The sample workspace uses a local Claude stand-in.

## Use your own profile

```
dotnet run --project src/CvCare.Desktop
```

Settings shows your data folder. New saves are encrypted using a key in Windows
Credential Manager, macOS Keychain or Linux Secret Service (install `libsecret-tools` and unlock
the keyring). Old readable JSON is upgraded one file at a time on save. Keep the
key when backing up your files. An encrypted file alone cannot restore a lost key.
PDF and clipboard exports are unencrypted.

**Settings → Your data** shows encrypted files, readable legacy files and read problems.
Use **Encrypt existing files** to upgrade readable files. **Create backup** saves the profile,
drafts, settings and applications to a new `.cvcare` file (up to 128 MiB). Choose a strong
passphrase of at least 16 characters and keep it separately. Provider credentials stay behind.
To restore, enter that passphrase and choose **Recover a copy**. This creates an encrypted
folder beside the backup. Copy the recovery path, set `CVCARE_DATA` to that folder and
restart CV Care. Your original workspace remains in place.

### Optional AI

The offline matcher uses keyword overlap and reorders original wording. In Settings
choose a provider, enter a model available to you, and apply settings. Online tailoring
sends the advert and profile evidence to that provider. Screenshots and a description of your
work go to it only when you add them. Template generation sends the
style description and existing design settings only. A provider may charge for usage.

| Choice | Setup |
|---|---|
| Anthropic | Save an Anthropic key or set `ANTHROPIC_API_KEY`. Use a Claude model with structured outputs and effort support. |
| OpenAI → API key | Save a key or set `OPENAI_API_KEY`. Choose a Chat Completions model with JSON schema support. |
| OpenAI → ChatGPT account | Continue in the system browser, authorize plan usage and choose a listed model. Requires an eligible account. |
| Google | Save a key or set `GEMINI_API_KEY`. Uses Google's OpenAI-compatible endpoint. |
| Ollama or OpenAI-compatible | Enter a trusted API base including `/v1` and a model with structured outputs. Local loopback may use HTTP. Keys are scoped to the endpoint. |

See [the AI pipeline](docs/ai-pipeline.md) for what the checks cover and where human
review still matters.

For a trusted Claude gateway, `ANTHROPIC_BASE_URL` must be HTTPS or HTTP on loopback,
without embedded credentials, a query or a fragment. The saved key is separate for each
gateway. An explicit `ANTHROPIC_API_KEY` takes precedence at the configured gateway.

## Release from GitHub

[Pull request and weekly checks](.github/workflows/checks.yml) run the tests and
[NuGet audit](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)
on three platforms. To repeat the synthetic Windows benchmarks locally, run
`dotnet run --project eng/PaperBench -c Release -- artifacts/bench` and then
`dotnet run --project eng/PaperBench -c Release -- workloads`. See `artifacts/bench/*.csv`.

Each push to `main` starts [Desktop installers](.github/workflows/release.yml).
GitHub Actions builds and tests on each target OS and CPU. It opens each
package and checks the files inside. Once every job passes, it verifies
the seven checksums and publishes one release with a tag
at the pushed commit. The release job alone requests `contents: write` using
the built-in GitHub token. Enable Actions and allow that permission and
release tag creation in repository or organization rules.

The app, packages and tag share version `1.1.<workflow run number>` (tagged
`v1.1.<number>`). Failed builds and manual runs can leave gaps. Keep the run
counter when changing the workflow. Bump the version prefix if resetting
the counter and revise the numbering before the MSI build limit of 65535.
The updater reads the latest public release from `adzamkomladev/cvcare`.
Keep the `vMAJOR.MINOR.PATCH` tags and the `CvCare-<version>-<rid>.<extension>`
filenames. It requires a matching uploaded asset with a GitHub SHA-256 digest
and a size of at most 128 MiB.

Once the workflow is on `main`, try a build without publishing via **Actions → Desktop installers
→ Run workflow**. Download the build artifacts from the run for seven days.
For a failed push, fix the failure and push again, or rerun the failed jobs
for the same commit. Check for an unpublished draft if an upload was interrupted.

## Build an installer locally

Run these commands on the target OS and CPU with the .NET 11 SDK and the
[NativeAOT build tools](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Use the Visual Studio C++ desktop workload on Windows, Xcode command line
tools on macOS, or clang, zlib development headers, binutils and dpkg-dev
on Ubuntu.

```
dotnet build
dotnet test --no-build
dotnet run eng/installer.cs -- 1.0.0
dotnet run eng/test-installer.cs -- 1.0.0
```

The build publishes NativeAOT and writes the packages and SHA-256 checksums
to `artifacts/installer`. On Windows it restores the pinned WiX tool and
validates the MSI. For standalone Microsoft tools, append the MSVC directory
containing `bin` and `lib` and the Windows SDK library directory containing
`um` and `ucrt` to the `eng/installer.cs` command. The package test compares
the extracted files with the last publish, so run it before building another
version.

For publisher-signed builds, follow the [signing setup](docs/decisions/0015-data-and-release-safety.md#release-setup).
The installer generates checksums after signing. Review the notices in `eng/installer/notices`
on dependency changes. The publish directory also contains debug symbols.

## Publish without an installer

For a local build you can drive headlessly, include `-p:CushtyDevTools=true`.
Omit that flag for distribution. The installers use the default, which excludes
the inspector and headless commands.

```
dotnet publish src/CvCare.Desktop -c Release -r win-x64 -p:CushtyDevTools=true -o artifacts/native
dotnet run eng/drive.cs -- --native "check"
```

For a different host, replace `win-x64` with `linux-x64`, `linux-arm64`,
`osx-arm64` or `osx-x64` and use `--native=<absolute path to CvCare>` in the
sample command. Keep the native PDFium library and the `Assets` and `licenses`
folders beside the executable.

The preview and PDF use the same layout and bundled fonts. CV Care checks the text
before opening the save dialog. If a character is missing from all the fonts, the
preview identifies its Unicode value so you can edit it before exporting. See the
[font coverage and PDF checks](docs/decisions/0012-print-fonts.md) and the
[supported sites and export timings](docs/decisions/0013-export-font-maps.md).

Built with [CushtyUI](https://github.com/Geevo/CushtyUI).
See [architecture](docs/architecture.md), [decisions](docs/decisions/) and
[working rules](AGENTS.md).
