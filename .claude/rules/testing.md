---
paths:
  - "tests/**/*.cs"
---

# Tests

- A name is a sentence about behaviour: `A_profile_that_cannot_be_read_is_never_overwritten`. It should still be true after a rewrite of the code.
- Go through public types. Don't open an `internal` up for a test; if it's hard to reach, that is about the design.
- Use the real thing where it's cheap: real files in a `TemporaryFolder`, the real window through `HeadlessHost`. Fakes stand only at the edges: `ScriptedModel` for the AI, `FakeAnthropic` for HTTP, `FakeKeys` for the credential store. No mocking library.
- Never touch the network, the user's data folder or Credential Manager.
- `Sample` is the one shared career. Change it with `with` in a test rather than growing it.
- For a rule that refuses, test both sides: what it stops and what it must let through.
- Check that a new test fails without the change it's for.
