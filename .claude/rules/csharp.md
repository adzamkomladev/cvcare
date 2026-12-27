---
paths:
  - "**/*.cs"
---

# C# here

The build enforces what it can (`.editorconfig`: primary constructors, collection expressions, switch expressions, patterns, target-typed `new`, nothing unused). This is what it can't judge.

## Which type

- **A value or a message: `sealed record`**, positional, immutable, changed with `with`. Small and copied a lot: `readonly record struct`.
- **An id: its own `readonly record struct` implementing `IStringId<T>`**, so that a `FactId` can't go where a `RequirementId` belongs. Add its converter to `StorageJson`.
- **One of several unrelated outcomes: `union`.** `public union TailoringResult(TailoredJob, AiFailure);`. Use it for what a method returns when it can fail in an expected way. No `bool` plus `out`, no nullable that means "failed" when the caller needs to know why.
- **Kinds of one thing, with members in common: `closed record`** with sealed records under it (`Fact`, `ClaimIssue`).
- **Neither a union nor a closed type in a saved document** unless its JSON shape is deliberately designed. Saved shapes stay plain (see `storage.md`).
- **Something that does work: `sealed class`** with a primary constructor taking what it needs. An interface only for a port, or where two implementations exist today.

## Switching on a union or a closed type

Use a switch *expression* and list every case with no `_`: the compiler then points at each place a new case has to be handled. A switch *statement* isn't taken as complete for returning, so don't end a method with one. `_` is right for enums and strings that come from outside.

```csharp
return await runner.RunAsync(Stage.ReadJob, input, cancellation) switch
{
    StageOutput<ReadJobAnswer>(var answer) => ToBrief(posting, answer),
    AiFailure failure => failure,
};
```

## Less to write

- **Primary constructors** for dependencies; use the parameter itself. Write a constructor out only when it does more than assign (`CvTailor`), and a field only for state or for something worked out once.
- **Collection expressions** everywhere: `[]`, `[.. items.Where(...)]`, `[first, .. rest]`, and `[with(StringComparer.Ordinal), ...]` when a set needs a comparer or a list a capacity. Return `IReadOnlyList<T>` from anything public.
- **`extension` blocks** for what reads as a member of a type but isn't its business: `issue.Describe()`, `requirements[id]`, `container.AsPanel()`. One block a receiver, in a static class named for what it adds. On a type we own, prefer a real member unless it would drag a concern into the wrong layer.
- **Patterns** over chains of checks: `is { Length: > 0 } text`, `is not { } key`, list patterns.
- **Raw strings** for JSON and text blocks. **`params ReadOnlySpan<T>`** for a helper that takes a few items. **`field`** for a property with a little logic.

The newest syntax is a means. If the plainer form is clearer to someone new to the file, use it.

## Clean and testable

- Work out the answer in a pure method, and do I/O at the edge. If a test would need a mock to check a rule, the rule is in the wrong place.
- Pass in time (`TimeProvider`), files (`DataFolder`) and the network (`HttpClient`). No statics that hold state.
- `internal` until something outside needs it. Tests go through what is public.
- Every async method takes a `CancellationToken` and passes it on. `async void` only on a CushtyUI `[Command]`, with everything it can throw caught.
- A method does one thing and fits on a screen. More than four parameters is a record waiting to be named.
- Names are whole words from the domain. A comment says why, or what can go wrong; never what the next line does.
