# ADR-0011: Model provider receipts, pinned versions, versioned prompts, and tenant usage guardrails

- Status: Accepted
- Date: 2026-12-06

## Context

`IModelProvider` previously accepted only a single prompt string and returned only a raw response string (`Task<string> GenerateAsync(string prompt, CancellationToken)`). As the platform moves from `MockModelProvider` to a real billable LLM (`OpenAI` via Semantic Kernel), that narrow contract creates four production blind spots:

1. **No answer receipts / traceability:** Token counts, latency, prompt version, and exact resolved model version are lost at the model boundary.
2. **Silent model drift:** Unpinned aliases (such as `latest` aliases) allow upstream model behavior to change without an explicit release decision.
3. **Unversioned prompts:** Editing system instructions in place prevents PR review, regression testing, and instant configuration-switch rollback.
4. **Unbounded cost and context growth:** Passing unbounded conversation history or allowing uncapped per-tenant requests/tokens exposes the platform to runaway API bills and noisy-neighbor exhaustion.

## Decision

1. **Structured model boundary (`IModelProvider`):**
   - Accept `ModelCompletionRequest` containing the immutable `SystemPrompt`, `PromptVersion`, bounded `History` turns, `UserMessage`, optional `Temperature`, and `MaxOutputTokens`.
   - Return `ModelCompletionResult` containing `Content`, `ProviderName`, `PinnedModelId`, `ResolvedModelVersion`, `PromptTokens`, `CompletionTokens`, and `LatencyMs`.
   - Keep `Microsoft.SemanticKernel` types strictly inside adapter implementations (`SemanticKernelModelProvider`); never expose them in HTTP or core contracts.
2. **Opt-in OpenAI adapter with fail-closed configuration:**
   - Default to `MockModelProvider` when `ModelProvider` configuration is absent so tests and unconfigured local hosts remain zero-secret and deterministic.
   - When `ModelProvider:Type` is `OpenAI`, require a non-empty API key (supplied only via `.NET` User Secrets or environment variables, never committed) and a pinned model identifier (rejecting unpinned `-latest` / `latest` aliases). Support an optional HTTPS/loopback `Endpoint` override for OpenAI-compatible gateways.
   - Cap transient retries and never retry `4xx` / context-too-large errors.
3. **Immutable versioned prompts (`IPromptRegistry`):**
   - Register immutable named prompt templates with explicit version identifiers (e.g., `v1`, `v2`).
   - Select the active version via configuration (`Prompts:ActiveVersion`, default `v1`) so rollback is a configuration change without code rewrites; fail closed at startup if the configured version does not exist.
4. **Bounded history and per-tenant usage guardrails (`ITenantUsageGuard`):**
   - `AgentOrchestrator` loads only the authenticated owner/tenant's conversation from `IConversationStore` and trims history to a bounded turn and character window before invoking `IModelProvider`.
   - Enforce per-tenant requests-per-minute and token-budget limits before model invocation, returning HTTP `429` (`RATE_LIMITED`) on exhaustion. The initial implementation is in-memory and will migrate to PostgreSQL in Sprint Slice 3 behind the same interface.
5. **Safe receipt metadata on `AgentResponse`:**
   - Include non-sensitive execution receipt metadata (`ModelProvider`, `ModelVersion`, `PromptVersion`, `PromptTokens`, `CompletionTokens`, `LatencyMs`) alongside `ConversationId` and the server-generated `X-Correlation-ID` (`AP-...`). Never include raw secrets, credentials, or prompt contents in error logs.

## Consequences

- Every model invocation produces structured telemetry and cost-metering inputs at one central platform boundary.
- Existing `IModelProvider` callers and tests update to `ModelCompletionRequest` / `ModelCompletionResult`.
- Durable cross-restart receipt storage and PostgreSQL-backed token ledgers remain scoped to Sprint Slice 3.
