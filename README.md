<picture>
  <source media="(prefers-color-scheme: dark)" srcset="src/CvCare.Desktop/Assets/cv-care-wordmark-dark.svg">
  <img alt="CV Care" width="260" src="src/CvCare.Desktop/Assets/cv-care-wordmark.svg">
</picture>

# CvCare

Build a general CV or tailor one to a job in a native C# desktop app. CvCare starts
offline. Your saved profile is the source of facts, and application drafts are separate
from both the profile and the original checked CV.

## Install on Windows x64

Double-click the release file `CvCare-<version>-win-x64.msi`, then open **CV Care**
from Start. It installs for your Windows account under `%LOCALAPPDATA%\Programs\CvCare`.
The installer includes the native application, PDF libraries and fonts. You do not need
to install .NET or configure an AI provider to start. An unsigned build can trigger an
unknown-publisher warning. Get it from a source you trust.

Close the app before installing a newer version. Remove it through **Settings → Apps →
Installed apps**. Uninstalling leaves your saved documents and system credentials intact.

## Try the sample

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), then run

```
dotnet build
dotnet test --no-build
dotnet run eng/drive.cs -- --window
```

The sample uses Ada Example and disposable files in `artifacts/drive`. In Settings,
select Claude and apply the change to exercise the stand-in. Paste an advert mentioning
Kubernetes and Terraform. The report shows the evidence and an unsupported claim.
The other remote models and browser login are disabled in the sample.

## Work with a CV

1. **Profile** accepts manual entries, pasted text, or a dropped PDF, DOCX, TXT or MD file.
   Choose **Import CV → Prefill for review**, then check each tab against **View source**.
   Work dates can come first or follow the title. Use month and year for both endpoints,
   or “Present” for a current role. Check **More** for work entries with ambiguous dates.
   Import reads visible text, so check links that appear as labels. Scans need OCR elsewhere.
   **Save** replaces the profile. **Discard** restores the saved version.
   Add languages and custom sections as individual facts.
2. **General CV** opens a separate draft with a live paper preview. Edit wording, move
   entries, or hide them. Save the draft to resume later. Reset pulls in the current
   profile, or the original snapshot when editing an application.
3. **Templates** lives inside the editor. Choose Classic or Modern, adjust columns,
   fonts, alignment, headings, bullets, spacing and colour, or try “compact teal right
   sidebar”. Save up to 50 named styles or set the default. The default applies to new
   and reset drafts. Export as a selectable A4 or Letter PDF, or copy Markdown.
4. **Tailor a CV** accepts pasted text or a public HTTPS job link. Fetching contacts
   that website even in offline matching mode. Paste the text if a site redirects or
   requires JavaScript or a login. Check skills locally, select only ones you have,
   and save them before tailoring.
5. **Applications** keeps the advert, status, notes, applied date, original CV and any
   saved edits. Select a job and use **Edit and export** to change its draft.

## Use your own profile

```
dotnet run --project src/CvCare.Desktop
```

Settings shows your data folder. New saves are encrypted using a key in Windows
Credential Manager or Linux Secret Service (install `libsecret-tools` and unlock
the keyring). Old readable JSON is upgraded one file at a time on save. Keep the
key when backing up your files. An encrypted file alone cannot restore a lost key.
PDF and clipboard exports are unencrypted.

### Optional AI

The offline matcher uses keyword overlap and reorders original wording. In Settings
choose a provider, enter a model available to you, and apply settings. Online tailoring
sends the advert and profile evidence to that provider. Template generation sends the
style description and existing design settings only. A provider may charge for usage.

| Choice | Setup |
|---|---|
| Claude | Save an Anthropic key or set `ANTHROPIC_API_KEY`. Use a model with structured outputs and effort support. |
| OpenAI | Save a key or set `OPENAI_API_KEY`. Choose a Chat Completions model with JSON schema support. |
| ChatGPT | Continue in the system browser, authorize plan usage and choose a listed model. Requires an eligible account. |
| Gemini | Save a key or set `GEMINI_API_KEY`. Uses Google's OpenAI-compatible endpoint. |
| Ollama or Compatible | Enter a trusted API base including `/v1` and a model with structured outputs. Local loopback may use HTTP. Keys are scoped to the endpoint. |

See [the AI pipeline](docs/ai-pipeline.md) for what the checks cover and where human
review still matters.

For a trusted Claude gateway, `ANTHROPIC_BASE_URL` must be HTTPS or HTTP on loopback,
without embedded credentials, a query or a fragment. The saved key is separate for each
gateway. An explicit `ANTHROPIC_API_KEY` takes precedence at the configured gateway.

## Build a Windows installer

On Windows with the .NET 11 SDK and the Visual Studio C++ desktop workload, run

```
dotnet build
dotnet test --no-build
dotnet run eng/installer.cs -- 1.0.0
```

The build restores the pinned WiX tool, publishes NativeAOT, creates and validates
the MSI, and writes a SHA-256 checksum beside it in `artifacts/installer`. Only the
MSI is needed to install. Increment the three-part version for each release. If you
use standalone Microsoft tools, append the MSVC directory containing `bin` and `lib`
and the Windows SDK library directory containing `um` and `ucrt` to the command.

The build does not sign code. For public releases, sign the executable before packaging
and the MSI after validation with your publisher certificate. Regenerate the checksum
after signing. Review the notices in `eng/installer/notices` on dependency changes.
Never distribute the whole publish directory, which also contains debug symbols.

## Publish without an installer

```
dotnet publish src/CvCare.Desktop -c Release -r win-x64 -o artifacts/native
dotnet run eng/drive.cs -- --native "check"
```

Use the Visual Studio C++ desktop workload on Windows. For Linux x64, publish on
Linux with clang and zlib development headers. Keep the native SkiaSharp and PDFium
libraries and the `Assets` folder, which holds the app's typefaces, beside the executable,
and include the font licence.

Built with [CushtyUI](https://github.com/Geevo/CushtyUI), with
[PaperPuff](https://github.com/vmiguellima/paperpuff) as a product reference.
See [architecture](docs/architecture.md), [decisions](docs/decisions/) and
[working rules](AGENTS.md).
