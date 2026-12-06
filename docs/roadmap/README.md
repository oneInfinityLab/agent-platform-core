# Roadmap

> **Active execution plan (single source of truth):** See [EXECUTION-PLAN.md](EXECUTION-PLAN.md) for the current Week 1 sprint, 3-track sequencing, and session operating rules.

## Guiding principle
Prove generic core locally before introducing enterprise-specific services or an alternate renderer. Each milestone should deliver a runnable, testable increment and update its documentation.

## Milestone 0 — Repository and architecture baseline
- [x] Public generic repository created.
- [x] Apache 2.0 license added.
- [x] Three-repository strategy documented.
- [x] Architecture and security baseline documented.
- [x] .NET 10 API and optional Semantic Kernel dependency build in Release configuration with 0 warnings and 0 errors.
- [x] Frontend production build verification passed in the latest recorded v0.1.0 release validation.
- [ ] CI.

## Milestone 1 — Local agent vertical slice
- [x] React + TypeScript + Vite frontend production build verified in the latest recorded v0.1.0 release validation.
- [x] .NET 10 Web API.
- [x] Provider-neutral model interface with local mock implementation.
- [x] Agent orchestration abstraction.
- [x] Semantic Kernel chat completion adapter implemented behind IModelProvider; API build and focused adapter tests pass.
- [x] Immutable tool metadata registry and constrained input-schema validation (covered by focused unit tests).
- [x] One compiled-in synthetic read-only catalog tool with schema validation, output bounds, server-side `agent:respond` authorization, and authenticated HTTP integration coverage. General tool execution remains out of scope.
- [ ] General interoperable MCP client integration. A local JSON-RPC subset and approval gate exist for the catalog tool; external MCP transport/server interoperability remains unverified.
- [x] Initial versioned `catalog-results` GenUI schema and allowlisted React renderer; broader interactive GenUI remains pending.
- [x] Focused executor, approval, HTTP, persistence-isolation, and renderer-contract tests. Broader prompt-injection, protocol interoperability, and production security assessment remain pending.

**Exit criterion:** a developer can run locally, submit a request, invoke an explicitly registered read-only tool, and render a validated structured response without Azure or OpenUI.

## Milestone 1C — Local OIDC authentication (released as v0.1.0)
- [x] Released as [v0.1.0](https://github.com/oneInfinityLab/agent-platform-core/releases/tag/v0.1.0). Verified implementation includes standard JwtBearer 10.0.15/OIDC discovery (IdentityModel 8.19.2), exact single-issuer/audience validation, RS256, required expiration and optional `nbf` validation, 60-second skew, immutable settings, explicit permission maps, duplicate-claim integrity, issuer-qualified identity, deny-by-default authorization, local Keycloak provisioning, and React PKCE login. RejectAll remains the no-configuration default; no production issuer is configured. API remains loopback-only. At the time of the v0.1.0 release, tool/MCP execution and GenUI rendering were not implemented.
- [x] Automated logout behavior: frontend tests verify application-local session clearing, no follow-up protected fetch without a session, signed-out state after remount, and a new sign-in redirect; API tests verify unauthenticated protected requests are rejected. Latest recorded run: 17 frontend tests and 129 API tests passed; Release build succeeded with 0 warnings/errors. Provisioning suite: 12 Pester tests passed. These are automated checks, not live browser logout.
- [ ] Live Keycloak browser end-session verification for both accounts, post-logout operation, and fresh re-login remains pending. User-confirmed browser checks previously verified login, API connectivity, expected permissions, and permitted mock-agent requests for both accounts.
- [ ] An already-issued self-contained JWT may remain valid at the API until expiry after sign-out; immediate individual-token revocation is not implemented. Removed keys may remain trusted in an instance's cached metadata until refresh; per-instance emergency key removal still requires proof.
- [ ] No production deployment issuer is configured. Independent Compose/container verification was not part of the recorded suite. Loopback remains unconditional; reverse-proxy support is absent, and loopback is not a complete network boundary if another ingress exposes the API.

## Milestone 1D — Identity-provider portability and Entra ID readiness
- [x] Architecture assessment and plan: [Milestone 1D plan](milestone-1d-identity-provider-portability.md). The first increment adds synthetic provider-neutral contract and claim-mapping tests only. Entra runtime support remains deferred and requires separate review.
## Milestone 2 — Security and extensibility
- [x] Explicit `RejectAll` authentication scheme when OIDC configuration is absent; partial or invalid OIDC configuration fails startup.
- [x] Standard JwtBearer authentication and provider-neutral identity mapping verified against a local HTTPS discovery/JWKS issuer; production deployment configuration is not supplied.
- [x] Deny-by-default operation authorization with owner/tenant lookup from the in-memory `IResourceOwnershipLookup`.
- [x] Kestrel HTTP tests for 401/403, body spoofing, cross-user/tenant denial, protected mock behavior, and log redaction.
- [ ] Prompt-injection and tool-abuse tests.
- [x] Unconditional loopback-only binding regardless of authentication configuration; URL, environment, port, Kestrel configuration, programmatic listener and guard-replacement tests pass. Reverse-proxy support is out of scope, and loopback is not a complete network security boundary if another local proxy/container ingress exposes the API.
- [x] The single compiled-in tool has schema-bounded inputs/outputs and a two-second declared timeout; the local approval workflow is bounded and expires. Global rate limits, cancellable external tool handlers, bounded agent loops, and overall request limits remain pending.
- [ ] Redacted audit/telemetry contracts.
- [ ] Dependency scanning, secret scanning, SBOM workflow.
- [ ] Developer extension guide.

## Milestone 3 — Self-hosted profile
- [ ] Supported deployment topology.
- [x] Initial owner/tenant-scoped local JSON persistence provider and configuration path; single-process demo only. Database-grade storage, encryption, migrations, retention, backup, recovery, and multi-instance safety remain pending.
- [ ] Backup, retention, upgrades, and operations guidance.
- [ ] Outbound network and secret-management validation.

## Future repository tracks

### Repository 2 — agent-platform-openui
Evaluate and integrate OpenUI as a separate presentation implementation. Review exact packages/runtime, license, telemetry, tool bridge, dependency tree, and security tests. Keep it aligned with core contracts.

### Repository 3 — solutions-advisory-copilot
Not to be created now. Derive a separate enterprise implementation from this core after generic architecture and extension points are proven. Integrations may include approved Azure AI, identity, knowledge, SharePoint, Teams, and monitoring services. Enterprise data/configuration remain outside this public repository.

## Progress discipline
Do not describe roadmap targets as completed capabilities. Update checkboxes only when backed by an implementation or verified artifact.

## Execution update — 2026-12-05

- The first M1D provider-neutral contract/test increment remains complete; no Entra runtime, packages, or multi-issuer support were added.
- M2 has a limited actual invocation path for `catalog.search`; only synthetic bundled catalog records are queried.
- M3 has local `tools/list` and approval-gated `tools/call` JSON-RPC endpoints. This is not yet general MCP client interoperability. Approval tests cover distinct same-tenant administrator approval and replay rejection.
- M4 has one schema-versioned allowlisted result component, not a general model-generated UI runtime.
- M5 has a provider-neutral conversation store interface and bounded local JSON persistence. It is not database-grade, multi-process safe, encrypted, or operationally complete.
- M6 is **not complete**. API and Vite health endpoints return HTTP 200. TCP connects to local port 8443, but the OIDC discovery request fails during TLS negotiation (`SEC_E_NO_CREDENTIALS` from Windows Schannel); Docker CLI is unavailable and no live browser automation ran. Automated integration uses a synthetic issuer. Live Keycloak authorization, post-restart app history, and the full local demonstration remain unverified.
- Latest API suite after these changes: 140 passed, 0 failed, 0 skipped. Frontend suite: 19 passed; Pester provisioning suite: 12 passed. Frontend production build and API Release build succeeded. These are automated checks, not live service evidence.
## Milestone 4 — Schema-driven interactive GenUI
- [x] Initial `catalog-results` schema version 1.0 and allowlisted React rendering with shape/version rejection tests.
- [ ] General interactive component registry, validated actions, forms, charts, and model-produced contract integration.

## Milestone 5 — Persistence and operational readiness
- [x] Initial file-backed conversation/message and minimal tool-outcome persistence with atomic replacement, bounded document size, schema version, and owner/tenant scoping tests.
- [ ] Relational/local database provider, migration tooling, encryption, backup/retention, multi-process safety, CI, observability, and operational recovery.

## Milestone 6 — End-to-end local demonstration
- [x] Full live Keycloak → API → authorized agent/tool → approval-gated MCP → GenUI → persistent history flow, including live Answer Receipt rendering, Keycloak IdP logout, and conversation retrieval after an actual `5081` API process restart (live-verified in Chrome on 2026-12-06; details in [EXECUTION-PLAN.md](EXECUTION-PLAN.md)).