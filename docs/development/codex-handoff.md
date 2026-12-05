# Codex Project Handoff

This file records accepted project decisions and current work state. Read it together with the linked repository documents before editing.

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
- GenUI is intended to be custom and schema-driven, with validation and an allowed component registry; the renderer is not implemented.
- `docs/architecture/diagrams/agent-platform-long-term-architecture.jpg` is a target-state plan, not an inventory of implemented features. OpenUI and Solutions Advisory remain separate future repositories. Go/Rust services are optional future specializations.
- ADR-0008 defines tool metadata and execution boundaries. ADR-0009 defines trusted identity, deny-by-default authorization, resource scope, and loopback binding. Tool execution remains disabled until its operation boundary is separately implemented and tested.
- Do not add OpenUI or Azure-specific dependencies to this repository.
- OpenUI and Solutions Advisory remain separate future repositories. Do not create them.
- Never add company/customer data, internal endpoints, proprietary configuration, or secrets to this public repository.

See README.md, docs/architecture/system-overview.md, docs/security/security-baseline.md, and docs/decisions/README.md.

## Git workflow

- Continue on feature/milestone-1c-oidc-authentication. Preserve the current HEAD and all working-tree content; never reset, force-push, stage unrelated files, or rewrite history.
- The current Milestone 1C execution instruction forbids commits, pushes, merges, and PRs. Do not modify main or develop.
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

## Latest handoff state

- Branch: `feature/milestone-1c-oidc-authentication`.
- HEAD: `a1da80c75b17e693297e60eb4b14888cdcc2eeb8` (`docs: finalize proposed oidc authentication policy`); the two pre-existing commits `a1da80c` and `3968e3b` remain in ancestry, two commits ahead of `origin/feature/solution-skeleton` at the last verified comparison.
- Current changes are uncommitted and unstaged. Preserve modified and untracked files, including `agent-platform-core.code-workspace` and the saved execution plan. No commit, push, merge, or PR was made.

## Remaining security limitations

- No production issuer or deployment claim map is configured; the default sample rejects all credentials, while a complete deployment OIDC block enables the standard JwtBearer adapter.
- Resource ownership is synthetic and in-memory, not persistent authoritative production storage.
- `/api/health` is public.
- Reverse-proxy protection is not implemented; loopback binds only the API listener and is not a complete network boundary.
- Tool execution and MCP execution are disabled. GenUI rendering and persistence are also not implemented.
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
