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
- [x] Push Sprint Slice 1 and verify green GitHub Actions CI run on `origin`.

### Sprint Slice 2 (Days 3–4): Real OpenAI + Traceable Receipts + Versioned Prompts
- [x] Draft ADR-0011 (`docs/decisions/0011-model-provider-receipts-and-prompt-versioning.md`) for structured `IModelProvider` completion results (`ModelCompletionResult`: `Content`, `ProviderName`, `PinnedModelId`, `ResolvedModelVersion`, `PromptTokens`, `CompletionTokens`, `LatencyMs`), immutable versioned prompts, and per-tenant usage guardrails.
- [x] Wire `Microsoft.SemanticKernel.Connectors.OpenAI` (`1.82.0`) with opt-in `ModelProvider:Type = OpenAI` + `.NET` User Secrets / environment variables (`ModelProviderSettings` keeps `MockModelProvider` as default when unconfigured, rejects unpinned `-latest`/`latest` aliases, and fails closed on missing/invalid config).
- [x] Upgrade `AgentOrchestrator` to load bounded conversation history from `IConversationStore` (`MaxHistoryTurns=10`, `MaxHistoryCharacters=8000`), inject versioned system prompt (`Prompts:ActiveVersion`, `v1`/`v2` config-switch rollback), propagate receipt metadata on `AgentResponse`, and enforce capped transient retries in `SemanticKernelModelProvider` (never retrying `4xx`/oversized requests).
- [x] Add per-tenant rate limiting and daily token budget guardrails (`ITenantUsageGuard` / `InMemoryTenantUsageGuard`, returning HTTP `429 RATE_LIMITED`) with full unit/integration coverage (**API Release build: 0 warnings, 0 errors; API tests: 144/144 passed**).

### Sprint Slice 3 (Days 5–6): PostgreSQL + Real Tenant-Scoped Search + Cross-Tenant Canary
- [x] Draft ADR-0012 (`docs/decisions/0012-postgresql-persistence-receipts-and-tenant-search.md`) for PostgreSQL persistence guarantees (EF Core / `Npgsql`, row-level `TenantId`/`OwnerUserId` scoping, atomic single-use approvals, `InferenceReceipts`, tenant-scoped `KnowledgeDocuments`).
- [x] Add loopback-bound `postgres` service (`postgres:17-alpine`) with healthcheck and named volume `postgres-data` to `compose.yaml` and placeholders to `.env.example`.
- [x] Implement EF Core / `Npgsql` providers (`AgentPlatformDbContext`, `EfConversationStore`, `EfResourceOwnershipLookup`, `EfApprovalStore`, `EfInferenceReceiptStore`, `EfKnowledgeSearchStore`) with opt-in `Persistence:Provider = PostgreSQL` (fail-closed if connection string missing) and safe `LocalFile` default, plus `GET /api/receipts`.
- [x] Replace hardcoded 3-tuple `Catalog` in `ReadOnlyToolExecutor` with `IKnowledgeSearchStore.SearchAsync(identity.TenantId, ...)` enforcing tenant isolation at the data layer.
- [x] Add real relational EF Core tests, automated **cross-tenant canary test** (`CrossTenantCanary_TenantBSearchNeverReturnsTenantACanaryDocument`), and **golden-question evaluation tests** (`GoldenQuestionEval_PromptVersionsProduceValidTraceableReceipts`) — **API Release build: 0 warnings, 0 errors; API tests: 151/151 passed**.

### Sprint Slice 4 (Day 7): Decomposition, UI Receipts, Doc Hygiene & Architecture Walkthrough
- [x] Decompose `AgentPlatformApplication.cs` (from 428 lines to 68 lines) into `Composition/PersistenceComposition.cs`, `Composition/AuthenticationComposition.cs`, and `Endpoints/AgentPlatformEndpoints.cs`.
- [x] Surface Answer Receipts (`modelProvider`, `modelVersion`, `promptVersion`, `promptTokens`/`completionTokens`, `latencyMs`) in `web/src/App.tsx` (**web tests: 22/22 passed; production build succeeded; Pester: 12/12 passed**).
- [x] Archive superseded AI session logs/handoffs into `docs/archive/` (`git mv`, preserving full Git history) and publish 1-page executive [architecture-walkthrough.md](../architecture/architecture-walkthrough.md).
- [x] Document sprint releases in `CHANGELOG.md` and push annotated Git tags (`v0.1.1-sprint1`, `v0.2.0-sprint2`, `v0.2.0-rc.1`, and final `v0.2.0` on `develop` after live walkthrough).
- [x] Complete live browser end-to-end walkthrough in Chrome (`http://127.0.0.1:5173` -> `https://localhost:8443` Keycloak with strict TLS/CRL -> `127.0.0.1:5081` API):
  - `local-user`: `/api/admin` `403` (`Admin console` hidden), `tools/list` `200`, agent message `200` with live Answer Receipt (`mock (mock-v1) · prompt v1 · 66/14 tokens · 0 ms`), `catalog.search` `200` + GenUI `Catalog results` card, approval requested (`240ab47c-3484-44fd-ad9b-37cd8d2a80ee`, `Pending`), live Keycloak Sign out confirmed (fresh IdP login prompt).
  - `local-admin`: `Admin console` `/api/user` `200` and `/api/admin` `200`, approved `240ab47c-3484-44fd-ad9b-37cd8d2a80ee` (`204 No Content`), requester-scoped status denied `403` (`AP-C57C9830E7DD48C9`), live Sign out confirmed.
  - `local-user` return + actual API process restart (`5081`): `Check status` `Approved` -> `Execute once` (`POST /api/mcp` `200`, GenUI rendered, status `Consumed`) -> killed & restarted `5081` API -> `Refresh history` (`200`, `2 messages · 2 tool executions`) and `Reopen` (`GET /api/conversations/1115d3f60e7446099a9cf3983be6addf` `200`) reloaded the full conversation cleanly. *(Note: live walkthrough ran in `Mock` + `LocalFile` mode; OpenAI API and PostgreSQL runtime paths are verified by automated suites and opt-in via User Secrets / `Persistence:Provider=PostgreSQL`.)*

- [x] **Track 1 Polish (`v0.2.1`):** Fixed Pester 3.x CI job (Run #9 100% green), cleared test-project `NU1903` SQLite advisory, added PostgreSQL `AgentPlatformDatabaseInitializer` + `POST /api/knowledge/documents` (`AgentAdmin`), fixed cross-account approval status `403` in `web/src/App.tsx`, added CI NuGet vulnerability gate, and published [Track 3 Solutions Advisory Blueprint](track-3-solutions-advisory-blueprint.md).
- [x] **Live PostgreSQL + OpenAI Wire-Path + Ingestion Validation (`v0.2.2`):** Verified live against running `postgres:17-alpine` (`127.0.0.1:5432`): fail-closed PostgreSQL & OpenAI config validation (missing connection string, missing API key, floating `-latest` alias), `AgentPlatformDatabaseInitializer` creating all 7 tables + baseline seed, `RejectAll` default (`401`), `POST /api/knowledge/documents` (`403` non-admin / `200` `AgentAdmin`), live SQL-level cross-tenant canary isolation (`Tenant B` retrieved 0 `Tenant A` documents), and `POST /api/agent/responses` -> `GET /api/receipts` via `SemanticKernelModelProvider` (`OpenAIChatCompletionService` HTTP `/v1/chat/completions` wire path; no external OpenAI API key stored in User Secrets on this machine).
- [x] **Cross-Repo Security & Quality Audit (2026-12-06):**
  - `agent-platform-core`: **152/152** API tests passing (0 errors), **0** vulnerable NuGet packages (`AgentPlatform.Api` + `Tests`), `RejectAll` default intact (only `/health` & `/api/health` anonymous), `0` hits on static secret/XSS/HS256/HTTP-metadata scan, zero Track 3 or company data in public repo (`ADR-0004`).
  - `solutions-advisory-copilot` (separate private repo at `v0.1.0-workflow-a`): **5/5** Release API tests passing (0 warnings/errors, incl. relational cross-tenant canary & golden RFP eval), **3/3** Web `vitest` tests + production Vite build passing, **0** vulnerable NuGet packages (`SQLitePCLRaw.lib.e_sqlite3 3.53.3`), `RejectAll` & RS256-only intact.
- [x] **UX Psychology Polish (`179a663`, 2026-12-06):** Applied behavioral UX principles to `web/src/App.tsx` & `web/src/styles.css` — Endowed Progress session readiness bar (`25% → 100%`), smart prompt chips above the composer to eliminate blank-page decision fatigue, and a value-first capability preview on the Sign-In card (`22/22` Web tests + production Vite build passing; `RejectAll` & OIDC invariants untouched).
- [x] **Agent Guardrails & Branch Sync (2026-12-07):** Synced `AGENTS.md`, `scout-context`, `ux-psychology`, and eval harness across `develop` (`4741fc9`) and `main` (`fe886ab`), and verified all recent GitHub Actions CI runs on `develop` green (`47698311026`).
- [x] **Security Hardening & Supply-Chain CI (`v0.2.4`, 2026-12-13):** Added adversarial [PromptInjectionAndToolAbuseTests.cs](../../tests/AgentPlatform.Api.Tests/Security/PromptInjectionAndToolAbuseTests.cs) (**157/157** Release API tests passing, 0 warnings/errors), authored [ADR-0013](../decisions/0013-reverse-proxy-and-forwarded-headers-policy.md) for reverse-proxy `ForwardedHeaders` policy, and added Gitleaks secret scanning + CycloneDX SBOM artifact generation to `.github/workflows/ci.yml`.

---

## Track 3 — `solutions-advisory-copilot` (Initialized Separately at `v0.1.0-workflow-a`)
- See [track-3-solutions-advisory-blueprint.md](track-3-solutions-advisory-blueprint.md) for the Day-1 repository boundary, RFP/Security Questionnaire workflows, Entra ID / reverse-proxy / `pgvector` checklist, and production hardening plan.
- Separate private repository initialized outside this public core with Workflow A (RFP & Security Questionnaire RAG + `pgvector` + allowlisted `cited-answer` GenUI v1.0 + Entra ID M1D `AllowedJwksHosts` config + cross-tenant canary CI).

---

## Session Operating Rules (Keep the Repo Clean)
1. **Start every session** by reading this file (`docs/roadmap/EXECUTION-PLAN.md`) and running `git status -sb`.
2. **One vertical slice per session:** Keep changes scoped, tested, and committed with Conventional Commits.
3. **Never weaken security invariants:** Preserve `RejectAll` default, RS256-only OIDC, issuer-qualified identity, server-side tenant scoping, no secrets in git/logs, and allowlisted GenUI.
4. **Update checkboxes here only after verification** (never mark an item done from assumptions).
