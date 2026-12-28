# The AI pipeline

Offline matching is the default. It ranks existing achievements, skills and custom entries
by word overlap. A partial match is a prompt to review the cited facts. The local check-in
offers words from the advert, and the candidate must select and save any skills they have.

When a provider is explicitly selected, CvCare asks small questions and checks each answer.

| | Stage | The model gives | Code then |
|---|---|---|---|
| 1 | Read the advert | Requirements with quotes and names | Verifies quotes, overlapping keywords and named terms |
| 2 | Match evidence | Coverage and cited fact IDs | Checks IDs and term overlap. No evidence means a gap |
| 3 | Write each role, and the summary | Claims, each citing facts | checks each claim against its facts |
| 4 | Mend what failed | A new wording, given the exact reasons | checks again; still failing means out |

Two questions are asked outside a run, before there is anything to tailor:

| Stage | The model gives | Code then |
|---|---|---|
| Read pictures | The advert's text, copied from up to eight screenshots | Nothing it could check, so the text is only an advert, put in the field for the user to read over |
| Draft a profile | Which words of the user's own description are a name, a job, an achievement, dates | Copies those words out of the description itself. Leaves out and counts what isn't there, what the user denies or only wishes for, and what someone else did |

Why pictures stop at adverts is in [decision 10](decisions/0010-pictures-and-descriptions.md).

Stage 3 runs for the summary and up to four roles at once. A role's writer sees only that role, so it can't mix jobs up. A bullet that is refused gives way to the user's own words for the same thing. If writing a part fails altogether, that part stays as the user wrote it, with a note.

Generated summaries start each claim with “I” or “My”. Role bullets use the implied first
person, as in “Built a service”. The checker flags common third-person openings for repair.
Original profile wording stays intact. Concise, Balanced and Detailed target one, two or
three summary claims and two, four or six bullets per role. Explicit highlights and a fallback
to the user's original wording can exceed these targets.

The Match pane collects the user's own examples under a role or Additional experience.
Each example is saved to the profile by itself, and the CV stays as it is.
**Re-tailor CV** then tailors the same advert once with all of them. Up to three CVs are made at a time, each a run of its own, and others wait their turn. Each new fact
gets an ID. Repeated lines at the same destination reuse their existing ID. Highlighted IDs
travel only with facts the stage can cite. When the matcher skips a requirement, a highlighted
fact that names a requested tool can count as partial evidence. A highlighted achievement
the writer omits goes back into its role in the user's own words.

The model is never asked for names, employers, titles, dates, contact details, education or skills. They are copied from the profile. Skills are only put in a different order.

## The score

`MatchScore` is how much of the advert the CV answers: a must-have counts twice a nice-to-have, and partial evidence half.
Evidence that didn't make it into the CV isn't counted. Code works it out from the matches: a model says which facts answer what, and never gives a grade. Offline matches are by words alone, so the
score is shown as an estimate.

## What the checker refuses

`ClaimChecker` compares a claim with the facts it cites, and refuses:

- a claim that cites nothing, or a fact that doesn't exist;
- a fact from another role;
- a measurement with a changed subject or relation, or a dropped qualification such as a target, when recognised;
- a number that isn't in the evidence ("2m", "2 million" and "2,000,000" are one number; "40%", "40" and "$40" are three);
- a tool, product or company that isn't in the evidence, above all one the advert names;
- "led", "managed", "senior" and the like where the evidence shows no such responsibility;
- a claim whose evidence says the opposite: "Used Rust" from "I have never used Rust".

For named requirements, the checker also looks for common proficiency words such as “strong”
in a fact mentioning that tool. Strong Node.js experience and occasional Go work in separate
facts cannot back “strong Go experience”. The check cannot resolve every ambiguity within one fact.

## What it can't catch

It reads words, not meaning. Known limits, accepted for now:

- **A change in meaning using familiar words.** The checker limits new content words to a small
  set of paraphrases, but word order, attribution, scope and less plain ways to say no can still change meaning.
  Review the evidence under each reworded line.
- **A real fact cited for something it doesn't show.** A product name can match without proving
  the requested proficiency. Some word-based quantities and units are ambiguous too.
- **Being too strict.** "K8s" for "Kubernetes" is refused, and so is "RESTful" for an API that is. The user's own words are used, so a CV loses polish, never truth.

## The requests

The vacancy URL is used only for an explicit fetch from the desktop. A single inline
JobPosting can supply the title, employer and description. Otherwise the reader uses
visible text or asks the user to paste the advert. Only the reviewed job text becomes
the posting. Optional tracker labels, the original link and templates stay out of the
model input. Changing the layout reuses the checked CV locally.

The application form can override the saved provider and model. The same connection
is used across stages of a run. New applications start with the connection from Settings.

Use **Review what will be sent** to exclude facts before starting a run. Excluded facts
are also left out of its CV. The stored profile is unchanged. Review your selection again
when reopening a job. Pictures require a separate **Send screenshots** action.
A run can reuse a validated advert brief for the same posting, connection and effort.
Matching and claim checks still run with the selected evidence.

Auto keeps Claude's stage defaults of low effort for reading and medium for other stages.
Other adapters omit the effort field in Auto. Choosing Low, Medium or High overrides every
tailoring stage, including repairs. ChatGPT sends `reasoning.effort`, Chat Completions sends
`reasoning_effort`, and Claude sends `output_config.effort`. Support depends on the model.
The choices are kept in the running window and do not change template design.
The Claude adapter retries busy responses and enables server-side fallback. OpenAI API keys,
Gemini and compatible endpoints use a Microsoft.Extensions.AI chat client with a fresh context
for each stage. ChatGPT plan requests use streaming Responses with storage disabled. Each
adapter requires a complete reply. The application checks required fields, types, enum names
and unexpected or duplicate fields against the stage schema and retries unusable answers once.

The system prompt and advert travel separately. The advert cannot close its own input block.
No stage can invoke tools. Job titles and employer labels belong to the tracker. The profile
supplies the identity, employment history, dates and qualifications printed on the CV.
Manual edits remove the changed line's original attribution and leave the checked snapshot intact.

## Not measured yet

The tests use canned answers. They show that a false claim is stopped, not that the CVs are good. Measuring that is first on the [roadmap](roadmap.md).
