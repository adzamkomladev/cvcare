---
paths:
  - "src/CvCare.Application/Ai/**"
  - "src/CvCare.Application/Tailoring/**"
  - "src/CvCare.Application/Import/**"
  - "src/CvCare.Domain/Grounding/**"
  - "src/CvCare.Domain/Evidence/**"
  - "src/CvCare.Infrastructure/Anthropic/**"
---

# The AI pipeline

`docs/ai-pipeline.md` has the whole design. In short: read the advert → match facts to requirements → write each role and the summary → check every claim in code → mend once → fall back to the user's own words.

- **The model proposes, code decides.** Whatever a model returns is a claim until code has checked it: a quote is looked for in the advert, an id in the facts, a claim against the facts it cites. Never add a path from an answer to a `CvLine` that doesn't go through `ClaimGrounder`.
- **Never ask for what is already known.** Names, titles, employers, dates and contact details are copied from the profile.
- **One stage, one question, a small answer.** A stage sees only the facts it needs; a role's writer never sees another role's.
- **A failed stage costs as little as it can.** Reading and matching end the run. Writing one part falls back to the user's words with a note.
- **Prompts** are `Assets/{stage}.md`, in plain sentences that say what to do and why. State a rule once. Input goes in named sections built by `PromptInput`, which is what stops an advert closing its own section.
- **Schemas** are `Assets/{stage}.json`: every object has `additionalProperties: false` and lists every property as required; no `minimum`, `maximum` or `nullable`. The matching record is in `Answers.cs`.
- **A new kind of refusal** is a new `ClaimIssue`, with words in `Describe()` that both the user and the model can act on, and cases in `ClaimCheckerTests` for what it must refuse *and* what it must let through. A checker that refuses good lines is a bug too.
- **The API**: look it up at platform.claude.com before changing the adapter; don't go by memory. Branch on status and `error.type`, never on message text. Use an answer only at `end_turn`.
