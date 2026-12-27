# 5. Truth is checked by code, not by a second model

**Decided.** A claim is accepted by `ClaimChecker`, which is ordinary code. No model is asked whether another model told the truth.

**Why.** Code gives the same answer every time, costs nothing, can be tested, and can say exactly why. What people invent on CVs, and models with them, is mostly numbers, tools and seniority, and those can be looked up.

**Costs.** It can't judge meaning, and sometimes refuses a fair rewording. `docs/ai-pipeline.md` lists the known limits. A model as a second reader could be added after the checker, to refuse more and never to accept what the checker refused.
