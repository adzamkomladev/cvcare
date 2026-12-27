# The AI pipeline

PaperPuff asks for a whole CV in one reply and then checks that the ids in it exist. The wording, which is where invention happens, is taken on trust. CvCare asks small questions and checks the wording.

| | Stage | The model gives | Code then |
|---|---|---|---|
| 1 | Read the advert | Requirements, each with a quote and the names in it | drops any whose quote isn't in the advert |
| 2 | Match evidence | For each requirement, how well it's met and by which facts | drops facts that don't exist; no fact left means a gap |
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

- **A stretch in ordinary words.** "Improved the API" may become "transformed the API". This is why each reworded line is marked, with its evidence under it.
- **A name that can't be told from a word**, when the advert doesn't mention it: one that opens a sentence ("Docker images built nightly") or is written in small letters ("java").
- **A real fact cited for something it doesn't show**, when no number, name or claim of responsibility gives it away.
- **Other numbers in words**: "thirty", "hundreds", "a third".
- **Being too strict.** "K8s" for "Kubernetes" is refused, and so is "RESTful" for an API that is. The user's own words are used, so a CV loses polish, never truth.

## The requests

`claude-opus-5-6` over the Messages API, streamed, with the answer held to a JSON schema. Reading runs at low effort and the rest at medium. An answer counts only if it ended by itself: one cut off, declined or off its schema is a failure, and is asked for once more where that can help. A busy service is tried again, waiting as long as it asks up to 30 seconds. Server-side fallback is on, so a request that Claude Opus 5.6 declines may be answered by another Claude model.

An advert is untrusted text. It goes in a named section it can't close, and since only checked claims get through, the most a hostile advert can do is waste a request.

## Not measured yet

The tests use canned answers. They show that a false claim is stopped, not that the CVs are good. Measuring that is first on the [roadmap](roadmap.md).
