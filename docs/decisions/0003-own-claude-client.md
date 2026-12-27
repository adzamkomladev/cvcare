# 3. A small client of our own for Claude

**Decided.** `AnthropicModel` speaks the Messages API over `HttpClient`, with source-generated JSON.

**Why.** The official SDK is the usual choice and was tried first. Version 13.25.0 gives over 3,600 trimming and AOT warnings when published, and fails on its first request, because it needs reflection-based JSON. CvCare uses one endpoint in one way.

**Costs.** Retries, streaming and changes to the API are ours to look after. `AnthropicModelTests` pins down what is sent. If the SDK comes to support NativeAOT, use it: only `Infrastructure/Anthropic` would change.
