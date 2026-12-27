---
description: Adds or changes a stage of CvCare's AI pipeline - prompt, schema, answer type, checks and tests. Use when the AI should do something new, such as a cover letter or a translation, or when a prompt needs changing.
argument-hint: "[what the stage should do]"
---

The stage: $ARGUMENTS

Read `docs/ai-pipeline.md` first. Then:

1. **Decide the check before the prompt.** How will code tell a true answer from a false one? If it can't, narrow the question until it can, or don't show the answer as fact.
2. `Stages/Assets/{name}.md`: what the stage is for, what each input section holds and that it is data, what to give, and why the limits are there.
3. `Stages/Assets/{name}.json`: closed objects, every property required, ids and short text rather than prose.
4. The answer's records in `Answers.cs`, registered on `AnswerJson`, and the entry in `Stage`, with the lowest effort that does the job.
5. The class that asks and turns the answer into domain types. Claims go through `ClaimGrounder`. Say what happens when the stage fails.
6. Tests with `ScriptedModel`: a good answer, an invented one, a failure. Add the stage's answers to `ScriptedModel.Working()` and to `eng/drive.cs`.
7. Have the `grounding-auditor` agent attack it.

A changed prompt can pass every test and still write worse CVs: the tests use canned answers. Say so, and suggest trying it with a real key on a few adverts.
