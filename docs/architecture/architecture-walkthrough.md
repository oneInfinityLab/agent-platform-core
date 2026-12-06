# Agent Platform Core — Architecture Walkthrough & Trade-Offs

A 1-page architectural overview for engineering leadership, security reviewers, and Solution Advisory demos.

## 1. Design Thesis: Treat the Model as an Untrusted Dependency

Most GenAI prototypes wire a frontend directly to an LLM SDK and rely on system prompts for access control. `agent-platform-core` places a **provider-neutral platform boundary** between the UI and every model/tool:

```text
React + PKCE UI  -->  ASP.NET Core 10 Platform Layer  -->  Model / Data / Tool Adapters
                      • OIDC/JWT + Claim Integrity         • OpenAI (Semantic Kernel) or Mock
                      • Deny-by-Default AuthZ              • PostgreSQL (EF Core/Npgsql) or LocalFile
                      • Versioned Prompts + Receipts       • Tenant-Scoped Knowledge Search
                      • Per-Tenant Rate & Token Guards     • Approval-Gated MCP Boundary
```

## 2. The Four Production Disciplines Built Into the Core

| Discipline | Implemented Mechanism | Key Files |
|---|---|---|
| **Tenant Isolation** | Server-side OIDC claims (`sub`, `tenant_id`, exact `app_permissions`), issuer-qualified `(issuer, subject)` keys, duplicate-claim JSON integrity checks, and SQL-level `WHERE TenantId == identity.TenantId` filtering. Verified by an automated **cross-tenant canary test** (`Tenant B` can never retrieve a `Tenant A` canary document). | `OidcPrincipalMapper.cs`, `JwtPayloadClaimIntegrity.cs`, `EfStores.cs`, `RelationalPersistenceAndCanaryTests.cs` |
| **Traceability (Answer Receipts)** | Every `/api/agent/responses` call records an `InferenceReceiptRecord` linked to the server-generated `AP-...` `X-Correlation-ID` and `ConversationId`: `ModelProvider`, `PinnedModelId`, `ResolvedModelVersion`, `PromptVersion`, `PromptTokens`, `CompletionTokens`, and `LatencyMs`. Surfaced in the UI and via `GET /api/receipts`. | `ApiDiagnosticsMiddleware.cs`, `AgentPlatformEndpoints.cs`, `web/src/App.tsx` |
| **Safe Releases & Rollback** | System prompts are immutable versioned templates (`PromptRegistry`: `v1`, `v2`) switched via `Prompts:ActiveVersion` without code changes. OpenAI configuration rejects floating `-latest` aliases and fails closed on missing keys. Golden-question evaluation tests run in CI. | `PromptRegistry.cs`, `ModelProviderSettings.cs`, `.github/workflows/ci.yml` |
| **Cost & Abuse Control** | `AgentOrchestrator` bounds conversation history (`10` turns / `8,000` chars). `SemanticKernelModelProvider` caps retries to transient `429`/`5xx` errors and never retries `4xx`/oversized requests. `ITenantUsageGuard` enforces per-tenant RPM and daily token budgets (`HTTP 429 RATE_LIMITED`). | `AgentOrchestrator.cs`, `SemanticKernelModelProvider.cs`, `TenantUsageGuard.cs` |

## 3. Governance & Presentation Safety

- **Separation of duties:** Local MCP `tools/call` requires a distinct same-tenant `agent:admin` approval with a 10-minute TTL and atomic single-use consumption (`ExecuteUpdateAsync` in EF Core).
- **Schema-driven GenUI (`ADR-0002`):** Only versioned, allowlisted React components (`catalog-results` v1.0) render structured tool output—zero model-generated HTML, JS, CSS, or unsafe URLs.
- **Zero-secret defaults:** Unconfigured hosts run `RejectAll` authentication, `MockModelProvider`, and local-file persistence. OpenAI keys and PostgreSQL credentials are supplied exclusively via `.NET` User Secrets or environment variables.

## 4. Explicit Trade-Offs & Deliberate Deferrals

- **Loopback-only API binding:** Intentionally enforced today (`ApiNetworkBindingPolicy`); reverse-proxy / ingress hosting requires a dedicated ADR before relaxing.
- **In-memory rate limiter vs. distributed store:** `InMemoryTenantUsageGuard` is behind `ITenantUsageGuard` so multi-instance deployments can swap in Redis/PostgreSQL without touching orchestrator logic.
- **Three-repository evolution (`ADR-0004`):** Generic core stays in `agent-platform-core`; enterprise domain connectors (RFP/CLM knowledge, Entra ID tenant configs, internal systems) belong in the separate `solutions-advisory-copilot` repository; alternative UI experiments (`agent-platform-openui`) remain parked until domain value is proven.
