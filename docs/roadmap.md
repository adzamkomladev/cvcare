# Roadmap

In the order they'd help most. Each is a job for `/new-feature` or `/new-stage`.

1. **Measure the AI.** Twenty or so made-up profiles and adverts, run against the real model: how many claims are refused, how many requirements found, and whether people prefer the result to their own CV. Do this before tuning a prompt or choosing a cheaper model.
2. **PDF export**, with one good template before a second. It has to work under NativeAOT, which rules out most libraries; spike that first.
3. **Asking before edits are lost.** Closing the window with an unsaved profile loses the changes today.
4. **Import** a CV from PDF, DOCX or pasted text, as facts the user confirms one by one.
5. **Editing a tailored CV by hand**, a changed line becoming the user's own.
6. **Fetching an advert by its address.** Needs a guard against addresses inside the user's network, and limits on size and time.
7. **Cover letters and translations**, as stages with checks of their own.
8. **A key store on Linux and macOS**, where a key now comes from the environment.
9. **Encrypting saved files.** They are protected by the user's account and nothing more.
10. **Choosing the model** in Settings, once item 1 can say what a cheaper one costs in quality.
