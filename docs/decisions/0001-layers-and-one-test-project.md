# 1. Four projects and one test project

**Decided.** Domain, Application, Infrastructure and Desktop, with dependencies pointing inwards, and one test project with a folder for each.

**Why.** Separate projects let the compiler keep the claim checker free of the network and the window. More of them, such as one for AI or one a feature, would add references to manage and protect nothing further: the pipeline is a use case, and its only outside part is behind a port. One test project builds once and shares its fakes.

**Costs.** Desktop references Infrastructure in order to compose it, so the rule that only `Composition.cs` uses it is kept by a test, not by the compiler.
