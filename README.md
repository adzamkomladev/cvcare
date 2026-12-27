# CvCare

Tailors your CV to a job, and never makes anything up.

You tell CvCare what you've done. Paste a job advert, and it works out what the job asks for, finds your evidence for it, and rewords your CV to show it. Every line the AI writes is checked against what you entered. A line with a number, a tool or a responsibility that isn't yours is thrown out, and you're shown what and why.

A C# relative of [PaperPuff](https://github.com/vmiguellima/paperpuff), built on [CushtyUI](https://github.com/Geevo/CushtyUI) as a small native app: no browser inside, and your data stays in files on your computer.

**This is the foundation**: profile, tailoring, applications and Markdown export work. PDF, templates and imports are on the [roadmap](docs/roadmap.md).

## Try it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```
dotnet build
dotnet run eng/drive.cs -- --window
```

This opens the app with a made-up profile and a stand-in for the AI, so it needs no key and costs nothing. Paste an advert that mentions Kubernetes and Terraform to see one line pass and one refused.

For the real thing:

```
dotnet run --project src/CvCare.Desktop
```

On Windows, add an [Anthropic API key](https://platform.claude.com/) under Settings; it's kept in Windows Credential Manager. Elsewhere, set `ANTHROPIC_API_KEY`. Tailoring a CV sends your profile and the advert to Anthropic. It uses Claude Opus 5.6, which needs an account with 30-day data retention.

## Build it as a native app

```
dotnet publish src/CvCare.Desktop -c Release -r win-x64
```

On Windows this needs the Visual Studio C++ Build Tools ("Desktop development with C++"); on Linux, `clang` and `zlib1g-dev`.

## Find your way

- [Architecture](docs/architecture.md): the projects, the folders and the rules between them
- [The AI pipeline](docs/ai-pipeline.md): how a CV is made, and what the checker can and can't catch
- [Decisions](docs/decisions/): what was chosen, and what it costs
- [AGENTS.md](AGENTS.md): the working rules, for people and for coding agents
