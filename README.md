<picture>
  <source media="(prefers-color-scheme: dark)" srcset="src/CvCare.Desktop/Assets/cv-care-wordmark-dark.svg">
  <img alt="CV Care" width="260" src="src/CvCare.Desktop/Assets/cv-care-wordmark.svg">
</picture>

# CvCare

Build a general CV or tailor one to a job in a native C# desktop app. CvCare starts
offline. Your saved profile is the source of facts, and application drafts are separate
from both the profile and the original checked CV.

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
   Review imported fields and dates before saving. Scanned images need OCR elsewhere.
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

## Publish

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
