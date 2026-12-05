# Agent Platform Core — Transition Handoff: M6 Verification to Full Non-Synthetic Application

Use this handoff in a fresh agent session to continue without losing local state, security invariants, or verification context.

## 1. Current Verified Repository & Service State (2026-12-05)

- **Repository:** `C:\Projects\2026\Presales Agent\agent-platform-core` (`oneInfinityLab/agent-platform-core`)
- **Branch & HEAD:** `feature/milestone-1c-oidc-authentication` at `6dabffc6c614b4d65350e585b14f0711e336da57` (4 local commits ahead of `origin/feature/milestone-1c-oidc-authentication`: `5be2131`, `e2a02cf`, `d083df0`, `6dabffc`; local branch `feature/hybrid-ux-m6-demo` also points to `6dabffc`). **Preserve these four commits.**
- **Local uncommitted files in worktree:**
  - Modified: `docs/development/codex-handoff.md`, `docs/local-keycloak-validation-checklist.md`
  - Untracked: `docs/implementation/M6-AGENT-HANDOFF.md`, `docs/implementation/REAL-APP-AGENT-HANDOFF.md`
- **Preserved local data & backups (do not delete or reset):**
  - Keycloak Docker volume `agent-platform-core_keycloak-data`
  - Conversation store `%LOCALAPPDATA%\AgentPlatformCore\conversations.json`
  - TLS backup `%LOCALAPPDATA%\AgentPlatformCore\backups\keycloak-tls-20261205-195506\`
  - Active local CA + CRL material `%LOCALAPPDATA%\AgentPlatformCore\oidc-ca-20261205-195506\`
  - `Agent Platform Local Development CA` in `Cert:\CurrentUser\Root` (thumbprint `6E6BDC2BDCB0E9D787D1F0FDD0FE78752B899712`)
- **Running local services verified live on host:**
  - Keycloak (`agent-platform-core-keycloak-1`, `quay.io/keycloak/keycloak:26.8.2`): `127.0.0.1:8443` (`healthy`), serving `server-revocation.fullchain.pem` with CRL DP `http://127.0.0.1:8765/agent-platform-dev.crl`
  - CRL HTTP server (`serve-crl.js`): `127.0.0.1:8765` (HTTP 200; CRL valid through `Dec 12 14:27:22 2026 GMT`)
  - Rebuilt API (`AgentPlatform.Api.exe`, `ASPNETCORE_ENVIRONMENT=KeycloakLocal`, profile `OIDC-JWT`): `127.0.0.1:5081` (port `5080` is unused)
  - Vite dev server (`web/` with `web/.env.local` proxying `/api` -> `http://127.0.0.1:5081`): `127.0.0.1:5173`
- **Latest verified checks:**
  - Strict TLS + online revocation (`X509Chain` `RevocationMode=Online`, `.NET HttpClient` `CheckCertificateRevocationList=$true`, `curl.exe -vI`, `Invoke-RestMethod`): passed; exact `issuer=https://localhost:8443/realms/agent-platform` and JWKS (`2` keys).
  - API Release build (`--no-restore`): 0 warnings, 0 errors.
  - API Release tests (`--no-restore`): 142 passed, 0 failed, 0 skipped.
  - Frontend tests (`npm.cmd test -- --run`) and production build (`npm.cmd run build`): 21 passed across 4 files; build succeeded.
  - Provisioning Pester 3.4.0 suite (on host with process-scoped execution policy bypass): 12 passed, 0 failed, 0 skipped.
  - Live HTTP checks on updated `5081` API & Vite proxy: `/health`, `/api/health`, `http://127.0.0.1:5173/`, `http://127.0.0.1:5173/api/health` -> `200`; all protected `/api/*` routes unauthenticated -> `401`; CORS allows `http://127.0.0.1:5173` and denies `http://evil.example`.

## 2. Remaining M6 Gate (Do First or Confirm with User)

M6 live browser verification is **PENDING** because `chrome_devtools` MCP could not attach (`DevToolsActivePort` missing). Before declaring M6 complete, verify via browser (or Chrome with `chrome://inspect/#remote-debugging` enabled) using `docs/local-keycloak-validation-checklist.md` §13:
1. `local-user` and `local-admin` login via Keycloak at `http://127.0.0.1:5173`.
2. Role checks (`/api/user` 200 for both; `/api/admin` 403 for `local-user`, 200 for `local-admin`).
3. `tools/list`, protected `catalog.search`, and `catalog-results` GenUI rendering.
4. Separate-admin approval (`local-admin` approves `local-user`'s pending request) + single-use `tools/call` execution + `409` replay rejection.
5. Live Keycloak logout + post-logout rejection.
6. Restart only the `5081` API process and confirm saved conversation + tool execution history reloads in **History**.

## 3. Non-Negotiable Architecture & Security Invariants

Preserve all existing invariants across every phase below:
- **Core vs. adapter boundaries (`docs/architecture/system-overview.md`):** Keep `AgentPlatform.Api` core dependent on abstractions (`IModelProvider`, `IAgentOrchestrator`, `IConversationStore`, `IApplicationAuthorizer`, `IResourceOwnershipLookup`, `ToolRegistry`), not cloud-proprietary SDKs in public contracts. Any change to core boundaries, public contracts, authorization, persistence guarantees, provider abstractions, or GenUI schemas requires an **ADR** under `docs/decisions/`.
- **Three-repo boundary (`ADR-0004`):** Generic self-hosted/OSS adapters belong in `agent-platform-core`; OpenUI belongs in future `agent-platform-openui`; company-specific connectors/Entra tenant configs/data belong in future `solutions-advisory-copilot`. Never commit secrets, tokens, private keys, or company data.
- **AuthN/AuthZ:** `RejectAll` remains the no-configuration default; strict single-issuer/audience, RS256-only, duplicate-claim integrity (`JwtPayloadClaimIntegrity`), exact `app_permissions` allowlist (`OidcPrincipalMapper`), issuer-qualified `UserId`, tenant scoping, and deny-by-default authorization (`DenyByDefaultApplicationAuthorizer`).
- **GenUI safety (`ADR-0002`):** Versioned schema validation on both server and client, allowlisted React components only; no raw HTML/JS/CSS, unsafe URL schemes, or arbitrary event handlers.

## 4. Phased Plan: Synthetic Demo -> Full Non-Synthetic Application

Execute in small, independently testable vertical slices. Update `docs/roadmap/README.md` checkboxes only when implemented and verified.

### Phase 1 — Real LLM & Multi-Turn Agent Orchestration
- **Selected target (user-confirmed):** **OpenAI API** via `Microsoft.SemanticKernel.Connectors.OpenAI` + `.NET` User Secrets / environment variables (keeping `MockModelProvider` as default when unconfigured and keeping API keys out of git and logs).
- **Current synthetic code:** `MockModelProvider` in `src/AgentPlatform.Api/AgentPlatformApplication.cs`; single-turn `AgentOrchestrator` (`src/AgentPlatform.Api/Agents/AgentOrchestrator.cs`); `SemanticKernelModelProvider` (`src/AgentPlatform.Api/Models/SemanticKernelModelProvider.cs`) already adapts `IChatCompletionService`.
- **Target changes:**
  1. Add an opt-in model provider configuration section (e.g., `ModelProvider:Type` = `Mock` | `OpenAI`, `ModelId`, `Endpoint` optional override, and `ApiKey` supplied only via `dotnet user-secrets` or environment variables—never committed) using `Microsoft.SemanticKernel.Connectors.OpenAI`. Keep `MockModelProvider` as default when unconfigured, and fail closed if `OpenAI` is selected without valid settings.
  2. Update `IModelProvider` / `AgentOrchestrator` (with ADR if contract changes) to pass bounded conversation history from `IConversationStore.GetAsync(identity.UserId, identity.TenantId, conversationId)` instead of only the latest message.
  3. Support streaming (`text/event-stream` or chunked updates) and explicit request/token/loop limits + timeouts.
  4. Update `web/src/App.tsx` to replace "mock agent" demo copy cleanly when a live provider is active while keeping clear UI labeling when `Mock` is active.
- **Verification:** Unit tests for config fail-closed behavior, history windowing, timeout/cancellation, and mock fallback; integration test with mocked HTTP handler for OpenAI chat completion.

### Phase 2 — Database-Grade Persistence & Durable Approvals (Milestone 5)
- **Selected target (user-confirmed):** **PostgreSQL** service added to `compose.yaml` (with a persistent named volume and `.env` credentials, never committed) + **EF Core / `Npgsql`** behind `IConversationStore`, `IResourceOwnershipLookup`, and durable approvals.
- **Current synthetic code:** `JsonFileConversationStore` (`src/AgentPlatform.Api/Persistence/JsonFileConversationStore.cs`), `InMemoryResourceOwnershipLookup` (`src/AgentPlatform.Api/Security/InMemoryResourceOwnershipLookup.cs`), and in-memory `Dictionary<Guid, Approval>` in `McpApprovalWorkflow` (`src/AgentPlatform.Api/Tools/McpApprovalWorkflow.cs`).
- **Target changes:**
  1. Author an ADR for persistence guarantees (PostgreSQL schema, EF Core migrations, tenant/owner isolation, durable approvals, retention/backup).
  2. Add a `postgres` service to `compose.yaml` (loopback-bound `127.0.0.1`, healthcheck, persistent named volume) and implement `IConversationStore`, `IResourceOwnershipLookup`, and a new `IApprovalStore` / `IAuditLogStore` using EF Core + `Npgsql` (preserving `JsonFileConversationStore` / `InMemoryResourceOwnershipLookup` only for opt-in/test profiles).
  3. Migrate `McpApprovalWorkflow` off in-memory state so pending/approved/consumed/expired approvals survive API restarts and prevent TOCTOU double-consumption atomically in SQL (`UPDATE ... WHERE consumed = false AND ...` or optimistic concurrency).
- **Verification:** Cross-user/cross-tenant isolation tests, atomic single-use approval concurrency tests, EF Core migration tests, and API restart persistence verification against local PostgreSQL.

### Phase 3 — Real Data Sources, Tool Executors & External MCP Client (Milestones 1, 2, 3)
- **Current synthetic code:** `ReadOnlyToolExecutor` (`src/AgentPlatform.Api/Tools/ReadOnlyToolExecutor.cs`) hardcodes `"catalog.search"` over 3 in-memory tuples; `/api/mcp` only serves local `tools/list` and approval-gated `tools/call`.
- **Target changes:**
  1. Replace the hardcoded `switch` in `ReadOnlyToolExecutor` with a dispatcher over registered `IToolHandler` implementations keyed by `ToolDefinition.Id`, enforcing schema validation, `IApplicationAuthorizer`, `ToolSideEffect`, timeout, and output byte cap uniformly.
  2. Implement real non-synthetic tools—for example:
     - **Tenant-scoped knowledge/document search** (SQLite FTS5 or PostgreSQL full-text / `pgvector` over ingested documents tagged with `tenant_id` and ACLs).
     - **External MCP client adapter** (`IMcpClient` over stdio or Streamable HTTP) with allowlisted server definitions, untrusted-metadata quarantine until admin registration, SSRF/private-IP egress guards (unless explicitly allowlisted), and response size/timeout caps.
  3. Support controlled write/side-effecting tools behind mandatory distinct-admin (or explicit user/policy) approval (`ToolSideEffect.Write` / `External`).
  4. Add prompt-injection and tool-abuse regression tests (ensuring tool output cannot smuggle instructions, alter `tenant_id`, or bypass `ToolRegistry` schema/permission checks).

### Phase 4 — Expanded Schema-Driven GenUI (Milestone 4)
- **Current synthetic code:** Only `catalog-results` v1.0 in `web/src/genui/catalogResults.tsx`.
- **Target changes:**
  1. Author/update GenUI schema ADR for additional component families (`cited-answer`, `data-table`, `comparison`, `checklist`, `chart`, `validated-form`).
  2. Enforce server-side schema validation of any structured UI payload emitted by the orchestrator/tools before returning to the client.
  3. Extend `web/src/genui/` registry and unit tests for strict version/shape rejection and XSS/URL-scheme safety.

### Phase 5 — Production Identity, Network Boundary & Operations (Milestones 1D, 2, 3)
- **Target changes:**
  1. **Network/Reverse Proxy:** Draft an ADR before relaxing `ApiNetworkBindingPolicy`; add explicit reverse-proxy / `ForwardedHeaders` allowlist mode, CORS config, and rate limiting.
  2. **Observability & Audit:** Emit redacted structured audit events (`AP-...` correlation ID, operation, actor `UserId`/`TenantId`, outcome—never tokens/secrets/PII bodies).
  3. **Identity portability (M1D):** Review and implement deployment OIDC profile guidance for production IdPs (e.g., Keycloak prod or Entra ID in downstream repo) without weakening strict validation.
  4. **CI:** Add GitHub Actions workflows for `.NET` build/test, `web` vitest/tsc/build, Pester tests, dependency/secret scanning, and SBOM generation.

## 5. First Commands for the Next Agent

1. Verify repo & running services:
   ```powershell
   git status -sb
   git log --oneline -n 6
   Get-NetTCPConnection -State Listen | Where-Object { $_.LocalPort -in 5081,5173,8443,8765 }
   ```
2. Check live OIDC + API health:
   ```powershell
   Invoke-RestMethod https://localhost:8443/realms/agent-platform/.well-known/openid-configuration | Select-Object issuer, jwks_uri
   Invoke-RestMethod http://127.0.0.1:5081/api/health
   ```
3. Run tests before editing:
   ```powershell
   dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release --no-restore
   Push-Location web; npm.cmd test -- --run; npm.cmd run build; Pop-Location
   powershell -NoProfile -ExecutionPolicy Bypass -Command "Invoke-Pester -Path 'scripts\tests\KeycloakDemoUserProvisioning.Tests.ps1'"
   ```
