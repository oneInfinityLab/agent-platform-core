# Roadmap

## Guiding principle
Prove generic core locally before introducing enterprise-specific services or an alternate renderer. Each milestone should deliver a runnable, testable increment and update its documentation.

## Milestone 0 — Repository and architecture baseline
- [x] Public generic repository created.
- [x] Apache 2.0 license added.
- [x] Three-repository strategy documented.
- [x] Architecture and security baseline documented.
- [x] .NET 10 API and optional Semantic Kernel dependency build in Release configuration with 0 warnings and 0 errors.
- [ ] Frontend build verification (implementation is present; npm is unavailable in the current environment).
- [ ] CI.

## Milestone 1 — Local agent vertical slice
- [ ] React + TypeScript + Vite frontend build verification (implementation is present).
- [x] .NET 10 Web API.
- [x] Provider-neutral model interface with local mock implementation.
- [x] Agent orchestration abstraction.
- [x] Semantic Kernel chat completion adapter implemented behind IModelProvider; API build and focused adapter tests pass.
- [x] Immutable tool metadata registry and constrained input-schema validation (covered by focused unit tests).
- [ ] First read-only tool and invocation path (must wait for server-side authentication and authorization).
- [ ] MCP client integration proof of concept.
- [ ] Versioned GenUI schema and custom renderer.
- [ ] Contract, integration, and security test coverage; focused adapter and registry unit tests pass, broader coverage remains.

**Exit criterion:** a developer can run locally, submit a request, invoke an explicitly registered read-only tool, and render a validated structured response without Azure or OpenUI.

## Milestone 2 — Security and extensibility
- [ ] Milestone 1C completion. Verified backend: standard JwtBearer 10.0.15/OIDC discovery (IdentityModel 8.19.2), strict single-issuer/audience validation, RS256, expiration/not-before, 60-second skew, immutable settings, explicit permission maps, duplicate-claim integrity, issuer-qualified identity, authorization, simulated HTTPS OIDC/JWKS, and key rotation/removal behavior. Added local Keycloak Compose/realm provisioning, PKCE React login, loopback-only CORS, and explicit user/admin permission endpoints. User-confirmed browser checks cover login, API connectivity, expected permissions and mock-agent requests for both accounts; independent Compose/container verification and logout/post-logout rejection remain pending. No deployment issuer is configured by default. Removed keys may remain trusted in an existing instance cache until refresh/restart; per-instance proof is required. Loopback remains unconditional; tool and MCP execution stay disabled.
- [x] Explicit `RejectAll` authentication scheme when OIDC configuration is absent; partial or invalid OIDC configuration fails startup.
- [x] Standard JwtBearer authentication and provider-neutral identity mapping verified against a local HTTPS discovery/JWKS issuer; production deployment configuration is not supplied.
- [x] Deny-by-default operation authorization with owner/tenant lookup from the in-memory `IResourceOwnershipLookup`.
- [x] Kestrel HTTP tests for 401/403, body spoofing, cross-user/tenant denial, protected mock behavior, and log redaction.
- [ ] Prompt-injection and tool-abuse tests.
- [x] Unconditional loopback-only binding regardless of authentication configuration; URL, environment, port, Kestrel configuration, programmatic listener and guard-replacement tests pass. Reverse-proxy support is out of scope, and loopback is not a complete network security boundary if another local proxy/container ingress exposes the API.
- [ ] Rate limits, timeouts, bounded tool loops, and request limits.
- [ ] Redacted audit/telemetry contracts.
- [ ] Dependency scanning, secret scanning, SBOM workflow.
- [ ] Developer extension guide.

## Milestone 3 — Self-hosted profile
- [ ] Supported deployment topology.
- [ ] Local/self-hosted persistence and configuration.
- [ ] Backup, retention, upgrades, and operations guidance.
- [ ] Outbound network and secret-management validation.

## Future repository tracks

### Repository 2 — agent-platform-openui
Evaluate and integrate OpenUI as a separate presentation implementation. Review exact packages/runtime, license, telemetry, tool bridge, dependency tree, and security tests. Keep it aligned with core contracts.

### Repository 3 — solutions-advisory-copilot
Not to be created now. Derive a separate enterprise implementation from this core after generic architecture and extension points are proven. Integrations may include approved Azure AI, identity, knowledge, SharePoint, Teams, and monitoring services. Enterprise data/configuration remain outside this public repository.

## Progress discipline
Do not describe roadmap targets as completed capabilities. Update checkboxes only when backed by an implementation or verified artifact.
