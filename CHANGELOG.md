# Changelog

All notable changes to `agent-platform-core` are documented in this file.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and Semantic Versioning.

## [0.2.4] — 2026-12-13 (Security Hardening: Prompt-Injection/Tool-Abuse Suite, ADR-0013 & Supply-Chain CI)
- **Added:**
  - Adversarial security test suite (`tests/AgentPlatform.Api.Tests/Security/PromptInjectionAndToolAbuseTests.cs`) covering prompt-injection privilege escalation, SQL injection in `catalog.search`, unregistered/traversal tool IDs, oversized/spoofed extra JSON properties, and forged/unapproved MCP execution (**157/157** Release API tests passing, 0 warnings/errors).
  - [ADR-0013](docs/decisions/0013-reverse-proxy-and-forwarded-headers-policy.md) defining the fail-closed reverse-proxy `ForwardedHeaders` policy (`KnownProxies`/`KnownNetworks`, `ForwardLimit = 1`, HTTPS ingress) while preserving loopback-only defaults.
  - Gitleaks secret scanning job and CycloneDX SBOM (`sbom-api-cyclonedx`) artifact generation in `.github/workflows/ci.yml`.

## [Unreleased] — 2026-12-07
- **Added / Synced:**
  - Synced `AGENTS.md`, `.agents/skills/scout-context`, `.agents/skills/ux-psychology`, and `.agents/evals/benchmark-tasks.md` on `develop` (`4741fc9`) and `main` (`fe886ab`).
  - Updated [docs/roadmap/EXECUTION-PLAN.md](docs/roadmap/EXECUTION-PLAN.md) marking Sprint Slice 1 CI verification complete and recording green GitHub Actions CI (`47698311026`).

## [0.2.3] — 2026-12-06 (UX Psychology Web Polish, Verified Demo Guide & Cross-Repo Audit)
- **Changed:**
  - Applied behavioral UX psychology polish to `web/src/App.tsx` and `web/src/styles.css` (`179a663`): Endowed Progress session readiness bar (`25% → 100%`), smart prompt chips above the composer to eliminate blank-page decision fatigue, and a value-first capability preview on the Sign-In card (`22/22` Web tests + production Vite build passing).
  - Updated [docs/demo/END-TO-END-DEMO-GUIDE.md](docs/demo/END-TO-END-DEMO-GUIDE.md) (`d6f17d5`) to the verified `v0.2.2` baseline and marked all verified M6 acceptance checklist items complete.
- **Audit:** Recorded full cross-repo security, NuGet (`0` vulnerable packages), and test audit in [docs/roadmap/EXECUTION-PLAN.md](docs/roadmap/EXECUTION-PLAN.md); `RejectAll` default, RS256-only OIDC, SQL-level tenant isolation, allowlisted GenUI, and ADR-0004 public-repo boundary verified intact.

## [0.2.2] — 2026-12-06 (Live PostgreSQL, OpenAI Wire-Path & Knowledge Ingestion Validation)
- **Verified Live (`postgres:17-alpine` on `127.0.0.1:5432`):**
  - Fail-closed startup on missing `ConnectionStrings:AgentPlatform`, missing `ModelProvider:ApiKey`, and floating `-latest` model IDs.
  - `AgentPlatformDatabaseInitializer` idempotent creation of all 7 relational tables and baseline `KnowledgeDocuments` seed.
  - `POST /api/knowledge/documents` RBAC (`403` non-admin, `200` `AgentAdmin`), live `catalog.search` retrieval, and SQL-level cross-tenant canary isolation (`Tenant B` returns 0 `Tenant A` rows).
  - `POST /api/agent/responses` + `GET /api/receipts` via `SemanticKernelModelProvider` (`OpenAIChatCompletionService` HTTP `/v1/chat/completions` wire path) persisting `Conversations`, `ConversationMessages`, and `InferenceReceipts` in PostgreSQL.
- **Audit:** `0` vulnerable NuGet packages across `AgentPlatform.Api` and `AgentPlatform.Api.Tests`; `RejectAll`, RS256-only OIDC, and zero-secrets invariants verified intact.

## [0.2.1] — 2026-12-06 (Track 1 Polish, Green CI & Track 3 Readiness)
- **Fixed:**
  - Pinned Pester 3.x in `.github/workflows/ci.yml` (`11313ac`) — GitHub Actions CI Run #9 passed **100% green** across all 3 jobs (`API`, `Web`, `Provisioning Scripts`).
  - Fixed live-discovered cross-account `403` in `web/src/App.tsx` by avoiding requester-scoped status polling during admin approval and clearing approval status on sign-out.
  - Resolved test-project transitive `NU1903` advisory by pinning patched `SQLitePCLRaw.lib.e_sqlite3` (`3.53.3`).
- **Added:**
  - `AgentPlatformDatabaseInitializer` (`Persistence:AutoInitialize`) for idempotent PostgreSQL schema creation and baseline seeding.
  - `POST /api/knowledge/documents` (`AgentAdmin` only, server-enforced `identity.TenantId`) for real tenant-scoped document ingestion into `IKnowledgeSearchStore`.
  - CI NuGet vulnerability gate (`dotnet list package --vulnerable --include-transitive`) in `.github/workflows/ci.yml`.
  - Track 3 starter architecture blueprint ([docs/roadmap/track-3-solutions-advisory-blueprint.md](docs/roadmap/track-3-solutions-advisory-blueprint.md)).

## [0.2.0] — 2026-12-06 (Week 1 Track 1 Complete — Live Browser Walkthrough Verified)

### Live Browser Walkthrough Verification (`v0.2.0`)
- Verified live in Chrome against healthy local Keycloak (`8443`, strict TLS + CRL `8765`), PostgreSQL (`5432`), rebuilt API (`5081`, `KeycloakLocal` / `OIDC-JWT`), and Vite (`5173`):
  - `local-user` sign-in, `/api/admin` `403`, `tools/list` `200`, agent response `200` with live Answer Receipt (`mock (mock-v1) · prompt v1 · 66/14 tokens · 0 ms`), `catalog.search` `200` + GenUI `Catalog results` card, pending approval creation, and live Keycloak IdP logout.
  - `local-admin` sign-in, Admin console `/api/user` & `/api/admin` `200`, separate-admin approval (`204`), requester-scoped status `403` enforcement, and live IdP logout.
  - `local-user` single-use `tools/call` execution (`200` -> `Consumed`), followed by stopping and restarting the `5081` API process and confirming `GET /api/conversations` (`200`) and `Reopen` (`200`) reloaded the saved conversation and both tool executions cleanly.

### Sprint Slice 3 & 4 — PostgreSQL Persistence, Receipts, Tenant Search Canary & Architecture Hygiene (`11ba6a3`, tag `v0.2.0-rc.1`)
- **Added ([ADR-0012](docs/decisions/0012-postgresql-persistence-receipts-and-tenant-search.md)):**
  - Loopback-bound `postgres` (`postgres:17-alpine`) service with healthcheck and `postgres-data` volume in `compose.yaml`.
  - EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.0`) relational layer (`AgentPlatformDbContext`) with `EfConversationStore`, `EfResourceOwnershipLookup`, `EfApprovalStore` (atomic single-use `ExecuteUpdateAsync`), `EfInferenceReceiptStore`, and `EfKnowledgeSearchStore`.
  - `GET /api/receipts` endpoint returning owner/tenant-scoped inference receipts linked to `X-Correlation-ID` (`AP-...`) and `ConversationId`.
  - SQL-level tenant-filtered knowledge search in `ReadOnlyToolExecutor` replacing hardcoded catalog tuples.
  - Automated relational SQL tests, cross-tenant canary test (`CrossTenantCanary_TenantBSearchNeverReturnsTenantACanaryDocument`), and golden-question evaluation tests (`151/151` API tests passing, `0` warnings/errors on `AgentPlatform.Api`).
  - Live Answer Receipt display below responses in `web/src/App.tsx` (`22/22` web tests passing, production build verified).
  - Executive 1-page [Architecture Walkthrough](docs/architecture/architecture-walkthrough.md).
- **Changed:**
  - Decomposed `AgentPlatformApplication.cs` (428 lines -> 68 lines) into `Composition/PersistenceComposition.cs`, `Composition/AuthenticationComposition.cs`, and `Endpoints/AgentPlatformEndpoints.cs`.
  - Archived superseded AI session logs and handoffs into `docs/archive/` via `git mv`.

### Sprint Slice 2 — Real OpenAI Provider, Receipts, Versioned Prompts & Usage Guardrails (`243a514`, tag `v0.2.0-sprint2`)
- **Added ([ADR-0011](docs/decisions/0011-model-provider-receipts-and-prompt-versioning.md)):**
  - `Microsoft.SemanticKernel.Connectors.OpenAI` (`1.82.0`) behind `IModelProvider` with fail-closed `ModelProviderSettings` (requires pinned model version + User Secrets/env API key; defaults safely to `MockModelProvider`).
  - Structured `ModelCompletionRequest` / `ModelCompletionResult` returning `ProviderName`, `PinnedModelId`, `ResolvedModelVersion`, `PromptTokens`, `CompletionTokens`, and `LatencyMs`.
  - Immutable `PromptRegistry` (`v1`, `v2`) with `Prompts:ActiveVersion` config-switch rollback.
  - Bounded multi-turn conversation history windowing (`10` turns / `8,000` chars) in `AgentOrchestrator`.
  - Per-tenant request rate and daily token budget guardrails (`ITenantUsageGuard` / `InMemoryTenantUsageGuard`) returning HTTP `429 RATE_LIMITED`.
  - Capped transient retries (`429`/`5xx`) in `SemanticKernelModelProvider` (never retrying `4xx`/oversized requests).

### Sprint Slice 1 — Credibility Cleanup, Frontend Bug Fixes & GitHub Actions CI (`fbb8b36`, tag `v0.1.1-sprint1`)
- **Added:**
  - `.github/workflows/ci.yml` running `.NET 10` Release build/tests, `web/` `vitest` + production build, and Windows Pester provisioning tests (`12/12`).
  - Canonical repo-as-memory execution plan (`docs/roadmap/EXECUTION-PLAN.md`).
- **Fixed:**
  - Removed hardcoded provider strings, 10-level nested ternary, and `POST` operation mislabeling in `web/src/api/client.ts`.
  - Reset `redirectCallback` latch in `web/src/auth/AuthProvider.tsx` after settling and removed unreachable branch in `web/src/errors/appError.ts`.
  - Aligned `docs/decisions/README.md` (ADR-0010 `Accepted`, ADR-0009 `Partially superseded`).
- **Removed:**
  - Dead Milestone 1B auth classes (`IRequestIdentityValidator.cs`, `RequestAuthenticationMiddleware.cs`) and misleading `401`-asserting zombie tests in `AuthorizationTests.cs`.

## [0.1.0] — 2026-12-05 (`df108e2`, tag `v0.1.0`)
- Milestone 1C baseline: ASP.NET Core `JwtBearer` OIDC/JWT single-issuer authentication, `RejectAll` default, duplicate-claim integrity (`JwtPayloadClaimIntegrity`), loopback binding policy, local Keycloak setup/provisioning, and React PKCE login.
