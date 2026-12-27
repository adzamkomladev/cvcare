# 2. .NET 11 and C# 15

**Decided.** `net11.0` and its default language version, with nothing in preview.

**Why.** Unions and closed types fit the two things this app is about, outcomes and kinds of fact: a case that isn't handled doesn't compile. CushtyUI 0.1.0 targets .NET 10 and was tried on .NET 11 before anything was built on it: it builds without warnings, runs, and publishes with NativeAOT.

**Costs.** .NET 11 has standard support, two years, where .NET 10 has three. Going back would mean replacing the unions and closed types by hand.
