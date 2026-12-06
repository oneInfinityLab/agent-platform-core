# Active Execution Plan — Repo-as-Memory

**Single source of truth for active delivery.** Do not rely on chat history across sessions, and do not create new overlapping handoff files. Update checkboxes here at the end of every verified PR/commit.

---

## Strategic Sequencing (ADR-0004 Three-Track Strategy)

1. **Track 1 — `agent-platform-core` (Active Now — Week 1):** Clean up technical debt, enable GitHub Actions CI, and replace synthetic mocks with real **OpenAI (Semantic Kernel + User Secrets)**, **PostgreSQL (EF Core / `Npgsql`)**, real tenant-scoped retrieval, answer receipts, versioned prompts, and token metering.
2. **Track 3 — `solutions-advisory-copilot` (Week 2+, after Track 1 is real):** Derive the enterprise Presales / Solution Advisory copilot (RFP, security questionnaire, and architecture advisory workflows with strict tenant isolation, citations, receipts, and governance) from the proven Track 1 core.
3. **Track 2 — `agent-platform-openui` (Parked):** Defer until Track 3 proves domain value; avoid premature UI-renderer abstraction.

---

## Week 1 Sprint — Make Track 1 Real & Demonstrable

### Sprint Slice 1 (Days 1–2): Credibility Cleanup & Green CI
- [x] Save canonical repo-as-memory execution plan (`docs/roadmap/EXECUTION-PLAN.md`) and align `docs/decisions/README.md` (ADR-0010 `Accepted`, ADR-0009 `Partially superseded`).
- [x] Delete dead Milestone 1B auth classes (`IRequestIdentityValidator`, `RequestAuthenticationMiddleware`) and remove the misleading zombie `401`-asserting tests in `AuthorizationTests.cs` (API Release tests: **133/133 passed**, 0 warnings/errors).
- [x] Fix frontend defects:
  - Remove hardcoded `"Keycloak"` / `"KeycloakLocal"` / `"app_permissions"` copy and 10-level nested ternary in `web/src/api/client.ts`.
  - Fix `operation` mislabeling in `web/src/api/client.ts` (every `POST` was tagged `"agent-response"`).
  - Reset module-level `redirectCallback` latch in `web/src/auth/AuthProvider.tsx` after settling.
  - Remove unreachable duplicate `"login_required"` branch in `web/src/errors/appError.ts`.
  - Add focused frontend regression test (`web/` tests: **22/22 passed**; `tsc --noEmit && vite build` succeeded).
- [x] Add `.github/workflows/ci.yml` running `.NET 10` Release build + tests, `web/` `vitest` + production build, and Pester provisioning tests (`12/12 passed` with `-EnableExit`) on push/PR.
- [ ] Push Sprint Slice 1 and verify green GitHub Actions CI run on `origin`.

### Sprint Slice 2 (Days 3–4): Real OpenAI + Traceable Receipts + Versioned Prompts
- [x] Draft ADR-0011 (`docs/decisions/0011-model-provider-receipts-and-prompt-versioning.md`) for structured `IModelProvider` completion results (`ModelCompletionResult`: `Content`, `ProviderName`, `PinnedModelId`, `ResolvedModelVersion`, `PromptTokens`, `CompletionTokens`, `LatencyMs`), immutable versioned prompts, and per-tenant usage guardrails.
- [x] Wire `Microsoft.SemanticKernel.Connectors.OpenAI` (`1.82.0`) with opt-in `ModelProvider:Type = OpenAI` + `.NET` User Secrets / environment variables (`ModelProviderSettings` keeps `MockModelProvider` as default when unconfigured, rejects unpinned `-latest`/`latest` aliases, and fails closed on missing/invalid config).
- [x] Upgrade `AgentOrchestrator` to load bounded conversation history from `IConversationStore` (`MaxHistoryTurns=10`, `MaxHistoryCharacters=8000`), inject versioned system prompt (`Prompts:ActiveVersion`, `v1`/`v2` config-switch rollback), propagate receipt metadata on `AgentResponse`, and enforce capped transient retries in `SemanticKernelModelProvider` (never retrying `4xx`/oversized requests).
- [x] Add per-tenant rate limiting and daily token budget guardrails (`ITenantUsageGuard` / `InMemoryTenantUsageGuard`, returning HTTP `429 RATE_LIMITED`) with full unit/integration coverage (**API Release build: 0 warnings, 0 errors; API tests: 144/144 passed**).

### Sprint Slice 3 (Days 5–6): PostgreSQL + Real Tenant-Scoped Search + Cross-Tenant Canary
- [ ] Draft ADR for PostgreSQL persistence guarantees (EF Core / `Npgsql` migrations, row-level `TenantId`/`OwnerUserId` scoping, atomic single-use approvals, `InferenceReceipts` / `UsageLedger` retention).
- [ ] Add loopback-bound `postgres` service with healthcheck and named volume to `compose.yaml`.
- [ ] Implement EF Core / `Npgsql` providers for `IConversationStore`, `IResourceOwnershipLookup`, durable `McpApprovalWorkflow`, and `InferenceReceipts` / `UsageLedger`.
- [ ] Replace hardcoded 3-tuple `Catalog` in `ReadOnlyToolExecutor` with real PostgreSQL full-text search over sanitized architecture/advisory documents filtered by `identity.TenantId` at the SQL layer.
- [ ] Add 1 automated **cross-tenant canary test** (Tenant A canary document must never appear in Tenant B search) and 1 **golden-question evaluation test** in CI.

### Sprint Slice 4 (Day 7): Live End-to-End Verification & Architecture Walkthrough
- [ ] Complete live M6+ browser verification: Keycloak login (`local-user` + `local-admin`) -> real OpenAI answer grounded in PostgreSQL docs -> cited GenUI card + visible Answer Receipt (`AP-...` trace ID, prompt `v1`, pinned model, tokens) -> separate-admin approval + single-use execution -> logout -> history reloads after API restart.
- [ ] Decompose `AgentPlatformApplication.cs` (428 lines) into vertical-slice endpoint/DI modules and archive stale AI session handoff logs out of active `docs/`.
- [ ] Publish a 1-page Architecture Walkthrough & Trade-Offs summary for executive/Solution Advisory demos.

---

## Session Operating Rules (Keep the Repo Clean)
1. **Start every session** by reading this file (`docs/roadmap/EXECUTION-PLAN.md`) and running `git status -sb`.
2. **One vertical slice per session:** Keep changes scoped, tested, and committed with Conventional Commits.
3. **Never weaken security invariants:** Preserve `RejectAll` default, RS256-only OIDC, issuer-qualified identity, server-side tenant scoping, no secrets in git/logs, and allowlisted GenUI.
4. **Update checkboxes here only after verification** (never mark an item done from assumptions).
