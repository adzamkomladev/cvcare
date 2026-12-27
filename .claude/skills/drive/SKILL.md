---
description: Drives the CvCare app headless as a person would - click, type, look at pictures - with a made-up profile and a stand-in for Claude. Use to see a page, to confirm a change works in the real app, or to reproduce something a user reported.
argument-hint: "[what to try]"
---

Try this in the app: $ARGUMENTS

1. `dotnet build`, then `dotnet run eng/drive.cs -- "<script>"`. Each run starts from `samples/profile.json`; `--keep` carries on with what the last one left.
2. A script is commands with `;` between them:
   - `size 1100 900`, `theme light`, `check` (problems with file and line), `sweep` (every width, theme and text size), `tree` (what is on the page)
   - `click "Tailor a CV" tab`, `click "Save" button`, `typeinto "Full name" "Ada"`, `wait "Saved" 5`, `expect "Delete" button`, `shot a.png`
3. Look at each picture in `artifacts/drive` before you say how a page looks.

The way through a whole tailoring, to adapt:

```
click "Tailor a CV" tab; typeinto "Job advert" "Kubernetes and Terraform wanted"; click "Tailor my CV" button; wait "Kept out of your CV" 10; check; shot tailor.png
```

The stand-in gives fixed answers. It shows that the app handles an answer, and nothing about how good Claude's answers are.
