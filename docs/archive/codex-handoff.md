# Codex Project Handoff

This file records accepted project decisions and current work state. Read it together with the linked repository documents before editing.

## Current execution state (2026-12-05 — M6 TLS, build, and 5081 API restart verified; browser checks pending)

This section supersedes the stale current-state statements in the earlier snapshots below (including prior references to `df108e2` with uncommitted work and the earlier `SEC_E_NO_CREDENTIALS`/Docker-unavailable blocker). Historical entries below are preserved as historical records.

- **Git baseline:** Branch `feature/milestone-1c-oidc-authentication` is at `6dabffc6c614b4d65350e585b14f0711e336da57` (4 local commits ahead of `origin/feature/milestone-1c-oidc-authentication`: `5be2131`, `e2a02cf`, `d083df0`, `6dabffc`; local branch `feature/hybrid-ux-m6-demo` points to the same commit; `docs/implementation/M6-AGENT-HANDOFF.md` is present as an untracked handoff file). The four local commits and all local data (`%LOCALAPPDATA%\AgentPlatformCore\conversations.json` and Keycloak Docker volume) are preserved untouched.
- **Implemented (local-demo scope):** Authenticated read-only `catalog.search` capability (`POST /api/tools/invoke`) over compiled-in synthetic catalog data; local JSON-RPC `tools/list`/`tools/call` subset (`/api/mcp`) with distinct same-tenant `agent:admin` approval (`/api/mcp/approvals`), 10-minute expiration, and single-use execution; one versioned allowlisted `catalog-results` GenUI renderer; and provider-neutral `IConversationStore` backed by a bounded local JSON file with owner/tenant-scoped conversation creation/history (`/api/conversations`). This remains a bounded local demo, not a general MCP client, database-backed persistence, or production-ready system. M1D remains synthetic contract/test coverage only.
- **Live TLS, CA/CRL, and Keycloak infrastructure (verified on host):**
  - `Agent Platform Local Development CA` is installed in the Windows current-user `Root` trust store; original `compose.yaml` and `mkcert` files are backed up under `%LOCALAPPDATA%\AgentPlatformCore\backups\keycloak-tls-20261205-195506\`.
  - Docker container `agent-platform-core-keycloak-1` (`quay.io/keycloak/keycloak:26.8.2`) is running and healthy (`127.0.0.1:8443`), serving `server-revocation.fullchain.pem` from `%LOCALAPPDATA%\AgentPlatformCore\oidc-ca-20261205-195506\` (SAN `DNS:localhost`, `IP:127.0.0.1`, Server Authentication EKU, CRL Distribution Point `http://127.0.0.1:8765/agent-platform-dev.crl`).
  - Local CRL server (`serve-crl.js` on `127.0.0.1:8765`) returns HTTP 200 (`605` bytes; `Last Update: Dec 5 14:27:22 2026 GMT`, `Next Update: Dec 12 14:27:22 2026 GMT`, no revoked certificates).
  - Strict TLS + online revocation validation succeeded: `X509Chain` (`RevocationMode=Online`, `RevocationFlag=EntireChain`) built `True`; `.NET HttpClient` (`CheckCertificateRevocationList=$true`) fetched OIDC discovery; `curl.exe -vI` returned `HTTP/1.1 200 OK` without insecure/no-revoke flags; `Invoke-RestMethod` confirmed exact `issuer=https://localhost:8443/realms/agent-platform` and JWKS (`2` keys).
- **Automated tests & builds (freshly rerun):**
  - API Release build (`dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release --no-restore`): **0 warnings, 0 errors** (`--no-restore` used because sandboxed NuGet access to user `NuGet.Config` was denied; no fresh NuGet restore claim is implied).
  - API Release tests (`dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release --no-restore`): **142 passed, 0 failed, 0 skipped** (synthetic HTTP/token/store tests).
  - Frontend tests (`npm.cmd test -- --run` in `web`): **21 passed across 4 files**.
  - Frontend production build (`npm.cmd run build` in `web`): succeeded (`tsc --noEmit && vite build`).
  - Keycloak provisioning Pester 3.4.0 suite (`Invoke-Pester` on host with process-scoped execution policy bypass): **12 passed, 0 failed, 0 skipped** (mocked REST; `Should Throw` was already replaced in `d083df0`; running inside the restricted sandbox fails due to Pester 3.4.0 console-buffer access `0x5`).
- **Updated API on port 5081 (live-verified at API/HTTP level):**
  - Stopped only the stale API process (PID `38308`, built `19:46:33`) on `127.0.0.1:5081` (port `5080` had no listener) and launched the rebuilt Release binary from `src/AgentPlatform.Api` with `ASPNETCORE_ENVIRONMENT=KeycloakLocal` on `http://127.0.0.1:5081`. Startup logs confirm `Authentication profile OIDC-JWT is active in environment KeycloakLocal` and content root `src\AgentPlatform.Api`.
  - Verified `GET /health` -> 200, `GET /api/health` -> 200, `GET http://127.0.0.1:5173/` -> 200, `GET http://127.0.0.1:5173/api/health` -> 200; unauthenticated `GET /api/user`, `GET /api/admin`, `GET /api/conversations`, `POST /api/conversations`, `GET /api/mcp/approvals`, `POST /api/agent/responses`, `POST /api/tools/invoke`, `POST /api/mcp`, `POST /api/mcp/approvals` all return **401**; CORS allows `http://127.0.0.1:5173` and rejects `http://evil.example`.
- **Blocked / Pending (M6 is NOT yet complete):**
  - Browser automation (`chrome_devtools` MCP) could not connect because Chrome remote debugging (`DevToolsActivePort`) was unavailable at `C:\Users\PhantomAxis\AppData\Local\Google\Chrome\User Data\DevToolsActivePort`.
  - Live browser end-to-end verification remains **PENDING** against the updated 5081 API: `local-user` and `local-admin` Keycloak sign-in, endpoint permission checks, protected `catalog.search` + GenUI rendering, distinct-admin approval + single-use `tools/call` execution, Keycloak logout / post-logout session checks, and conversation persistence across an actual API process restart.

## Historical snapshot: earlier M1D/M5 state (2026-12-05, superseded above)

This section is the current status and supersedes the historical v0.1.0 snapshot and older handoff-state entries below.

- Current branch remains `feature/milestone-1c-oidc-authentication` at `df108e2eb484fd7197072d031a94e132e972b68d`; the pre-existing dirty files and the current uncommitted, unstaged implementation changes are preserved; the untracked M1D plan and ignored workspace file remain untouched. No stage/commit/push/merge was performed.
- Added one actual authenticated read-only `catalog.search` capability and a protected invocation endpoint. Only compiled-in synthetic catalog data is accessible; the route and service recheck `agent:respond`.
- Added a local JSON-RPC `tools/list`/`tools/call` subset. Calls require a distinct same-tenant `agent:admin` approval, expire after ten minutes, and can be consumed once. Approval is memory-only. This is not yet a general MCP client/transport implementation.
- Added one versioned `catalog-results` GenUI schema and an allowlisted React renderer; unknown component/version/shape are rejected.
- Added provider-neutral `IConversationStore` with a bounded local JSON file provider, atomic replacement, owner/tenant scoped history endpoints, and minimal tool outcome history. This is single-process demo persistence, not a relational database, encryption, migration/backup/retention, or production storage.
- M1D remains synthetic contract/test coverage only. No Entra packages, credentials, runtime configuration, or multi-issuer support were introduced.
- Latest tests: API 140 passed / 0 failed / 0 skipped; frontend 18 passed; frontend build succeeded; API Release build succeeded; Pester provisioning tests passed **12/12**. NuGet restore was not rerun; .NET tests/build used existing local assets with `--no-restore`.
- M6 is not complete: Docker CLI is unavailable. API and Vite health endpoints return HTTP 200; local port 8443 accepts TCP, but OIDC discovery fails at TLS negotiation with Windows Schannel `SEC_E_NO_CREDENTIALS`. No live Keycloak login/logout or real local browser workflow was verified.

## Hybrid UX delivery update (2026-12-05)

This is the latest local execution record and supersedes the earlier UI/TLS verification bullets above. Branch and repository HEAD remain unchanged. The dirty files and untracked content present before this work were preserved; no branch, staging, commit, push, merge, reset, clean, stash, or rebase operation was performed.

- Read the current master execution prompt and Hybrid UX plan from the GitHub feature branch because both files are absent from this local checkout. The locally committed/current handoff and source remained authoritative for the actual checkout state.
- Replaced the authenticated test-shell presentation with one role-aware React workspace shell: Workspace, Tools, Approvals, History, and an Admin Console shown only after the API accepts `/api/admin`. The signed-out state is visually aligned with the shell. Existing OIDC provider and protected API client are reused; no package was added.
- Workspace calls the protected agent response and real `catalog.search` endpoint, renders the existing allowlisted `catalog-results` GenUI component, and labels mock model responses and synthetic data honestly. Tool metadata is obtained through the existing JSON-RPC `tools/list` route, including registered schema, permission, side-effect, timeout and size limits.
- Source review of the captured diagnostic `AP-0354B0F8AB5C4DE5` found only the safe log entry naming `POST /api/mcp`; it did not record caller identity or approval state. The old UI enabled `tools/call` immediately after requesting approval, while the API deliberately rejected an unapproved request. The integration suite reproduced the pre-approval denial. This is the demonstrated code path that explains the observed failure class, but the historic request's exact approval state cannot be proven from its redacted log.
- Kept authorization strict and made the workflow visible: an AgentAdmin-only queue lists pending same-tenant requests; requester status is owner/tenant scoped; a different admin remains required; the original requester can execute only after the API reports `approved`. Pending, expired, or consumed execution returns conflict; another requester/tenant remains forbidden; replay remains single-use.
- Added `POST /api/conversations` behind `AgentUser` and associate successful direct/approved tool outcomes with the authenticated owner/tenant conversation. History APIs return these per-conversation tool events. These are additive local-demo API surfaces using the existing store/workflow; no identity or permission data is accepted from request payloads.
- Verification: API Release tests **142 passed, 0 failed, 0 skipped**; API Release build **0 warnings, 0 errors**; frontend tests **21 passed across 4 files**; frontend production build succeeded; provisioning Pester tests **12 passed**. .NET commands used `--no-restore` and an alternate output directory because PID 38308 held the normal Release API DLL/apphost open. No restore/network claim is implied.
- Current local HTTP checks: Vite page, API health on 5081, and Vite-proxied API health returned HTTP 200. Keycloak TCP port 8443 was reachable, but a new PowerShell discovery request failed during TLS receive and Schannel `curl.exe` returned `SEC_E_NO_CREDENTIALS` (HTTP status 000). Docker CLI is unavailable in this session. No certificate, trust, Keycloak or environment configuration was changed.
- Browser automation remains unavailable: the Node computer-use kernel failed to initialize with `failed to write kernel assets: The system cannot find the path specified. (os error 3)`. No live user/admin login, approval, browser GenUI rendering, browser logout, or authenticated history-after-process-restart check was performed. Unit/API integration and local store recreation tests are not substitutes for these checks.
- The running API process on 5081 was preserved and not restarted. It holds its normal Release output open, so it does not yet serve the additive routes in this work. Restarting it safely also requires resolving the current live Keycloak TLS/backchannel issue. Do not claim the live application is ready for the new flow until a newly built OIDC-JWT API is started and the browser journey is exercised.

**M6 remains incomplete.** Verified implementation includes local synthetic catalog search, limited approval-gated local MCP-style calls, one versioned GenUI component, and owner/tenant-scoped JSON history. Live TLS/OIDC discovery, live browser identity flows, separate-account admin approval, and persistence across an actual API process restart remain unverified in this run. Continue by restoring strict Windows TLS/OIDC discovery, then restart only the API on 5081 with the updated build and perform the user/admin browser journey. Never weaken certificate/revocation validation, authorization, tenant scope, or the RejectAll default.
## Current release snapshot (2026-12-05)

This snapshot supersedes older execution-state statements below; those entries are retained as historical records. The released Milestone 1C branch is `feature/milestone-1c-oidc-authentication`, HEAD `df108e2eb484fd7197072d031a94e132e972b68d`, and GitHub release `v0.1.0` points to that commit. The branch was pushed to `origin`; the release/tag history must not be rewritten.

- At the v0.1.0 release validation: API tests **129 passed, 0 failed, 0 skipped**; API Release build **0 warnings/errors**; frontend tests **17 passed** and production build succeeded; provisioning Pester tests **12 passed, 0 failed**. The tests are synthetic/mocked where indicated by the validation checklist; they do not establish a live logout result.
- User-confirmed browser evidence verifies fresh Keycloak login for `local-user` and `local-admin`, API connectivity, expected `/api/user` and `/api/admin` outcomes, and permitted mock-agent requests. Automated logout tests verify local session clearing/no protected fetch after logout and return to signed-out state. **Live browser verification of Keycloak identity-provider session termination, post-logout behavior, and re-login remains pending.**
- A previously issued self-contained access JWT is not immediately revoked by application logout and may remain accepted until its expiration. The API does not implement a token denylist, per-request user-status check, or CAE integration.
- No production issuer or Entra ID tenant is configured. `RejectAll` remains the no-configuration default; exact issuer/audience, RS256-only, explicit permission allowlists, loopback-only binding, and general-purpose and write-capable tool/MCP execution remain prohibited. Resource ownership is synthetic/in-memory; reverse-proxy support is absent.
- At the time of this historical snapshot, Milestone 1D was planning only in [the identity-provider portability plan](../roadmap/milestone-1d-identity-provider-portability.md). Do not begin Entra implementation until a separate review authorizes it.

When manually completing the pending browser checks, use the steps in [the local Keycloak validation checklist](../local-keycloak-validation-checklist.md). Never record credentials or token contents.

## Repository and project purpose

- Repository: oneInfinityLab/agent-platform-core
- Public generic agent platform foundation under Apache-2.0.
- Keep the core provider-neutral and suitable for local/self-hosted use.
- This is not the future enterprise Solutions Advisory implementation.

## Accepted architecture decisions

- Frontend: React + TypeScript + Vite.
- Backend: .NET 10 LTS. ADR-0007 supersedes the .NET 8 target recorded in ADR-0006.
- Semantic Kernel is optional and must stay behind internal abstractions; keep its types out of public request/response contracts.
- MCP belongs at the tool integration boundary.
- GenUI is intended to be custom and schema-driven, with validation and an allowed component registry; one limited catalog-results renderer exists; the broader renderer remains to be implemented.
- `docs/architecture/diagrams/agent-platform-long-term-architecture.jpg` is a target-state plan, not an inventory of implemented features. OpenUI and Solutions Advisory remain separate future repositories. Go/Rust services are optional future specializations.
- ADR-0008 defines tool metadata and execution boundaries. ADR-0009 defines trusted identity, deny-by-default authorization, resource scope, and loopback binding. Only the constrained synthetic read-only catalog tool exists; future tools must pass the same explicit operation authorization and bounded execution controls.
- Do not add OpenUI or Azure-specific dependencies to this repository.
- OpenUI and Solutions Advisory remain separate future repositories. Do not create them.
- Never add company/customer data, internal endpoints, proprietary configuration, or secrets to this public repository.

See README.md, docs/architecture/system-overview.md, docs/security/security-baseline.md, and docs/decisions/README.md.

## Git workflow

- Continue on feature/milestone-1c-oidc-authentication. Preserve the current HEAD and all working-tree content; never reset, force-push, stage unrelated files, or rewrite history.
- The current task forbids staging, commits, pushes, merges, and PRs. Do not modify main or develop.
- Draft PR #1 was closed without merging.
- Use Conventional Commit types: feat, fix, security, docs, refactor, test, chore, and build.
- Branch categories are feature/<short-description>, bugfix/<short-description>, security/<short-description>, docs/<short-description>, and chore/<short-description>.

See docs/development/branching-and-commits.md and CONTRIBUTING.md.

## Implemented

- React + TypeScript + Vite frontend with an API health indicator.
- .NET 10 Web API health endpoint and mock-backed agent response flow.
- Provider-neutral IModelProvider, local MockModelProvider, request/response contracts, and IAgentOrchestrator.
- POST /api/agent/responses rejects empty messages and messages over 4,000 characters.
- Optional SemanticKernelModelProvider adapts a host-registered IChatCompletionService to IModelProvider; the sample API keeps the mock provider by default.
- Immutable ToolRegistry metadata and a constrained JSON Schema profile for input validation. It rejects duplicate tool ids and schema/input keys, undeclared and missing arguments, wrong types, out-of-range values, oversized input, and oversized arrays.
- No tool executor or invocation endpoint exists. Registry discovery and model selection do not authorize execution.
- Standard JwtBearer/OIDC authentication is composed with `UseAuthentication` and `UseAuthorization` only when complete deployment settings are supplied. With no OIDC settings, the explicit `RejectAll` scheme rejects all credentials. A post-validation mapper creates an issuer-qualified application identity; legacy raw-token validator types are not registered in the application authentication path. The protected HTTP route requires `agent:respond`, and `AgentOrchestrator` repeats authorization before model invocation.
- DenyByDefaultApplicationAuthorizer resolves owner and tenant through IResourceOwnershipLookup (immutable in-memory implementation) before resource authorization. Requests supply only resource IDs, never owner or tenant data.
- External binding is prohibited regardless of authentication registration. The binding policy checks supported URL/configuration paths and guards programmatic Kestrel listeners; proxy and forwarded-header support remain out of scope.
- Historical M1B verification: 36 tests passed. The current partial M1C change set has separate fresh verification results below.

Relevant code is under src/AgentPlatform.Api/; frontend files are under web/; tests are under tests/AgentPlatform.Api.Tests/.

## Architecture diagram and implementation status

- The long-term architecture diagram is stored at `docs/architecture/diagrams/agent-platform-long-term-architecture.jpg` and linked from README and the system overview. Treat its future services and capabilities as planned architecture, not implemented code.
- Completed implementation increments: Milestone 1 local API/model vertical slice; Milestone 1A identity and authorization scaffold; Milestone 1B security boundary hardening. Current implementation includes the mock-backed agent API, optional Semantic Kernel abstraction, metadata/schema-only tool registry, reject-all authentication default, authorization checks, loopback enforcement, and synthetic in-memory ownership lookup.
- The three-repository plan remains: public Apache-2.0 provider-neutral `agent-platform-core` (React + TypeScript + Vite, .NET 10, Semantic Kernel abstraction, MCP boundary, custom schema-driven GenUI); future separate `agent-platform-openui`; future separate `solutions-advisory-copilot` with approved Azure and internal integrations. Neither future repository is to be created as part of this task.
- Go and Rust remain optional future specialized services and are not current dependencies.

## Historical handoff state (superseded by the current execution state above)

- Branch: `feature/milestone-1c-oidc-authentication`.
- HEAD at the last actual repository inspection: `df108e2eb484fd7197072d031a94e132e972b68d`, tracking `origin/feature/milestone-1c-oidc-authentication`.
- Current changes are uncommitted and unstaged. Preserve modified and untracked files, including `agent-platform-core.code-workspace` and the saved execution plan. No commit, push, merge, or PR was made.

## Remaining security limitations

- No production issuer or deployment claim map is configured; the default sample rejects all credentials, while a complete deployment OIDC block enables the standard JwtBearer adapter.
- Resource ownership is synthetic and in-memory, not persistent authoritative production storage.
- `/api/health` is public.
- Reverse-proxy protection is not implemented; loopback binds only the API listener and is not a complete network boundary.
- Only the synthetic read-only catalog tool, local approval-gated MCP subset, one allowlisted GenUI component, and local JSON conversation history are implemented; general tool/MCP, broader GenUI, and database-grade persistence remain incomplete.
- Do not claim production readiness.

## Milestone 1C architecture and current implementation status

- ADR-0010 is Accepted. Its decision selects ASP.NET Core standard JWT Bearer/OIDC discovery and a provider-neutral application identity mapper.
- Preserve provider-neutral application identity, authorization, and ownership contracts. A narrow HTTP-boundary mapper consumes only an authenticated principal; no provider-specific claims or framework identity objects flow into the application layer.
- Accepted policy: one explicitly configured issuer and audience per deployment; exact validation; RS256 only; 60-second clock skew; a 5-to-15-minute access-token target; issuer-specific claim mappings and explicit permission allowlists; immutable startup configuration; and documented issuer/key emergency disablement and JWT revocation limits.
- The API must stay loopback-only throughout Milestone 1C, even with valid JWT authentication. Reject-all remains the default; missing or invalid configuration fails closed. Tool and MCP execution remain disabled.
- Gate A is complete and loopback binding is unconditional. Gate B is complete: standard handlers collapse repeated raw JSON claim properties, so a narrow post-validation check examines the original signed payload and rejects conflicting subject/tenant values before application identity construction. JwtBearer 10.0.15 resolves to IdentityModel 8.19.2. Local HTTPS discovery/JWKS tests cover token validation, metadata, authorization, claim mapping, key rotation/removal, and redaction. No production issuer is configured; tools and MCP remain disabled.

## Next recommended milestone

Supply and review deployment-specific issuer, audience, claim names, and permission mappings before enabling OIDC outside synthetic tests. Keep `RejectAll` as the no-configuration default, loopback-only binding, provider-neutral identity contracts, and disabled tool/MCP execution. Persistent ownership and production network controls remain separate work; do not make Entra ID mandatory.
## Current environment and validation

- The actual repository checkout is open in VS Code; verify its path before future work.
- .NET SDK 10.0.404 is available.
- `dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release` passed: 0 warnings, 0 errors.
- Latest verified API test results are recorded in the Milestone 1C execution update below; the 36-test count is historical and must not be used as current evidence.
- Node.js and npm are not installed, so the frontend build is pending.
- Preserve user-owned untracked files; do not add them unless the user asks.
- Default sandboxed build initially lacked write access under `obj`; the authorized build/test commands succeeded with repository write access. Forced NuGet restore succeeded; a separate default package-list attempt was blocked by restricted access to `api.nuget.org`, so do not infer general outbound NuGet reachability.
- Current local work may include changes not yet committed; inspect git status and history rather than relying on this summary.

## Next work

1. Supply deployment-specific issuer, audience, claim names, and exact permission values when a provider is selected; do not put guessed values in source or public configuration.
2. Complete an operational key-removal exercise on every active instance. A known removed key may remain accepted while that instance retains cached metadata; verify old-key rejection and replacement-key acceptance, not merely restart.
3. Replace synthetic in-memory ownership with persistent authoritative storage in a separately scoped milestone.
4. Add authorization audit contracts and operational request limits before any tool executor.
5. Add MCP only at the tool integration boundary; treat discovery as untrusted metadata until approved and registered.
6. Implement the custom schema-driven GenUI contract and renderer after the request flow is stable.

Keep work in small increments and commit directly to the feature branch. If verification is blocked, report the specific limitation and continue with independent work. Do not create PRs or merge.

## Historical pre-Gate-B implementation update (2026-12-04)

- ADR-0010 was formally accepted; bounded Milestone 1C implementation was authorized.
- Branch is `feature/milestone-1c-oidc-authentication` at HEAD `a1da80c75b17e693297e60eb4b14888cdcc2eeb8`. The two existing local commits remain in ancestry; work is unstaged/uncommitted and the untracked workspace file is preserved. No commit, push, merge, or PR was made.
- Gate A is complete: unconditional loopback enforcement passed 28 focused authorization/network integration tests, covering configuration and environment paths, UseUrls, programmatic Kestrel listeners, callback replacement, and bound loopback addresses.
- Gate B is blocked: IdentityModel 8.19.2 `JsonWebTokenHandler` and `JwtSecurityTokenHandler` collapse repeated raw JSON singular claim names to the last value. Conflicting duplicate subject/tenant claims therefore cannot be rejected from the standard authenticated principal. Do not add a custom JWT parser or production authentication mapping until an acceptable standard-handler-compatible fail-closed solution is approved and verified.
- Selected package: `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15; resolved IdentityModel dependencies are 8.19.2. Production JWT/OIDC remains unimplemented; reject-all remains the default. NuGet restore succeeded. Release build passed with 0 warnings/errors and the full API suite passed 43 tests (0 failed, 0 skipped). `git diff --check` result is reported in the final execution report.

## Latest Milestone 1C implementation update (2026-12-04)

- Branch remains `feature/milestone-1c-oidc-authentication` at HEAD `a1da80c75b17e693297e60eb4b14888cdcc2eeb8`. The two existing local commits remain in ancestry. No files were staged and no commit, push, merge, or PR was made. The untracked `agent-platform-core.code-workspace` and all prior untracked documentation remain preserved.
- Gate A remains complete. Gate B is now complete: after standard JwtBearer validation, `OnTokenValidated` obtains the validated `JsonWebToken` and applies a narrow original-payload integrity check for top-level configured subject/tenant claims, required subject/not-before, and malformed/unsupported payload fail-closed behavior. Conflicting duplicates reject identity; identical duplicates are accepted. Standard IdentityModel exclusively performs JWT signature, issuer, audience, algorithm, and lifetime validation.
- The production composition uses JwtBearer/OIDC discovery only with complete immutable configuration for one HTTPS issuer and one audience. With no OIDC section, it registers only the explicit `RejectAll` scheme. Partial or invalid settings fail startup. It enforces exact issuer/audience validation, RS256, 60-second skew, required expiration and not-before, no inbound claim mapping, no token saving, no detailed errors, and no token-id/raw-token logging. Permission mapping is exact and allowlisted; roles/groups/scopes are not expanded.
- The OIDC backchannel is restricted to HTTPS on the configured issuer origin, redirects are disabled, and discovery issuer/JWKS origin are checked before identity mapping. API binding remains unconditionally loopback-only.
- The local simulated HTTPS OIDC/JWKS suite passed 53 tests. It covers discovery and metadata failures, signature/lifetime/algorithm/audience checks, duplicate and malformed claims, spoofing, resource/tenant denial, endpoint classification, permission allowlisting, log redaction, rotation, removed-key behavior, and a synthetic 5-minute token lifetime. Full API suite: 109 passed, 0 failed, 0 skipped. API Release build: 0 warnings/errors. Both restores were up to date. Transitive `Microsoft.IdentityModel.*` packages resolve to 8.19.2. Actual provider-issued token lifetime remains unverified because no provider is configured.
- Key lifecycle limitation: an already-running instance may continue accepting a known key while it remains in cached metadata. The configured automatic refresh interval is 12 hours and refresh throttle is 5 minutes. The test proves an updated instance rejects the old token and accepts the replacement. Emergency response requires isolating all instances and proving both outcomes on each; restart alone is not proof, and no SLA is claimed.
- No deployment issuer/audience/claim map or real provider is configured. Resource ownership remains synthetic/in-memory; health is public liveness-only; reverse-proxy support is absent; tools/MCP are disabled. These and deployment/operational controls prevent a production-readiness claim.
- `git diff --check` passed with no whitespace errors; Git reported only LF-to-CRLF conversion warnings for tracked files. The working tree is intentionally modified and unstaged; preserve it for review. No stage/commit/push/merge/PR was performed.
- Environment: .NET SDK 10.0.404 is available; `node` and `npm` are not installed in this session, so the frontend build remains unverified.

## Local Keycloak login implementation update (2026-12-04)

- Added a development-only Keycloak Compose service pinned to `quay.io/keycloak/keycloak:26.8.2`, with `start-dev`, HTTPS-only listener binding on loopback, health/readiness check, persistent named data, and declarative `agent-platform` realm/client/claim configuration. `.env.example` contains placeholders only; actual `.env` is ignored.
- Added local TLS setup and interactive demo-user provisioning scripts. The realm's `PlatformAdmin` and `PlatformUser` roles remain separate from the explicit `app_permissions` user attribute. The provisioner assigns allowlisted application permissions independently. API mapping remains exact/case-sensitive.
- Added an opt-in `KeycloakLocal` API config profile with the local issuer/audience/claims/permissions. The normal no-configuration path remains `RejectAll`; API listener remains loopback-only. CORS allows only the configured local frontend origin.
- Added React login/logout/callback handling through `oidc-client-ts` Authorization Code + PKCE, with OIDC transaction state in session storage and access/ID token user state held in memory. Added authenticated user/admin permission checks and mock-agent request UI. No client secret or token logging/storage was added. The API exposes `/api/user` (`agent:user`) and `/api/admin` (`agent:admin`) solely to demonstrate explicit server-side permission checks.
- Backend verification after changes: Release API build succeeded with 0 warnings/errors; full API suite passed 112 tests (0 failed, 0 skipped). Tests cover the new user/admin 401/403/200 behavior and local-origin CORS allow/deny.
- Environment: .NET SDK 10.0.404 is available. Node/npm and Docker/Docker Compose were not installed in that session. Therefore frontend dependency resolution/build, Compose validation, Keycloak readiness, realm import, actual Keycloak-issued token validation, and browser end-to-end login/logout were unverified at that time. Subsequent user-confirmed browser screenshots verify login, API connectivity, expected user/admin authorization, and permitted mock-agent requests for both demo accounts; logout and post-logout rejection remain pending. No real provider was contacted and no credentials were created during that earlier session.
- Milestone 1C remains incomplete; do not call this production-ready. Existing limits remain: one issuer/audience, immutable config, synthetic ownership, public health endpoint, cached signing-key removal delay, no proxy support, no immediate JWT revocation, no tools/MCP. No files were staged or committed; no push, merge, or PR was created. Preserve all existing changes and the untracked workspace file.
