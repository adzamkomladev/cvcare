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
   With an AI provider, **Add screenshots** reads the advert from pictures. You can also paste
   or drop them. Each job you add gets a run of its own: three are made at a time, and you can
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
Linux with clang and zlib development headers. Keep the native PDFium
library and the `Assets` and `licenses` folders beside the executable.

The preview and PDF use the same layout and bundled fonts. CV Care checks the text
before opening the save dialog. If a character is missing from all the fonts, the
preview identifies its Unicode value so you can edit it before exporting. See the
[font coverage and PDF checks](docs/decisions/0012-print-fonts.md) and the
[supported sites and export timings](docs/decisions/0013-export-font-maps.md).

Built with [CushtyUI](https://github.com/Geevo/CushtyUI).
See [architecture](docs/architecture.md), [decisions](docs/decisions/) and
[working rules](AGENTS.md).
