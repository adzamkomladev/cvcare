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

Stage 3 runs for the summary and up to four roles at once. A role's writer sees only that role, so it can't mix jobs up. A bullet that is refused gives way to the user's own words for the same thing. If writing a part fails altogether, that part stays as the user wrote it, with a note.

The model is never asked for names, employers, titles, dates, contact details, education or skills. They are copied from the profile. Skills are only put in a different order.

## What the checker refuses

`ClaimChecker` compares a claim with the facts it cites, and refuses:

- a claim that cites nothing, or a fact that doesn't exist;
- a fact from another role;
- a number that isn't in the evidence ("2m", "2 million" and "2,000,000" are one number; "40%", "40" and "$40" are three);
- a tool, product or company that isn't in the evidence, above all one the advert names;
- "led", "managed", "senior" and the like where the evidence shows no such responsibility.

## What it can't catch

It reads words, not meaning. Known limits, accepted for now:

- **A change in meaning using familiar words.** The checker limits new content words to a small
  set of paraphrases, but word order, negation, attribution and scope can still change meaning.
  Review the evidence under each reworded line.
- **A real fact cited for something it doesn't show.** A product name can match without proving
  the requested proficiency. Some word-based quantities and units are ambiguous too.
- **Being too strict.** "K8s" for "Kubernetes" is refused, and so is "RESTful" for an API that is. The user's own words are used, so a CV loses polish, never truth.

## The requests

Claude uses streaming Messages, with low effort for reading and medium for other stages.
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
