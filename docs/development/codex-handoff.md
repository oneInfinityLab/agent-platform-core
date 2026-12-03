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

- Work on feature/solution-skeleton. Recheck the current head and its relationship to origin/feature/solution-skeleton before editing; preserve newer commits and never reset or force-push.
- The user asked for direct commits to this branch. Do not create, reopen, or update PRs. Do not merge into or commit to develop or main unless the user changes the instruction.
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
- RequestAuthenticationMiddleware establishes application identity only from validator-approved claims; AuthenticatedIdentity has an internal constructor. The shipped validator rejects every credential; JWT validation and production identity providers are not implemented. The HTTP route and AgentOrchestrator both require agent:respond before model invocation.
- DenyByDefaultApplicationAuthorizer resolves owner and tenant through IResourceOwnershipLookup (immutable in-memory implementation) before resource authorization. Requests supply only resource IDs, never owner or tenant data.
- External binding readiness is derived from the effective trusted validator, trusted authorizer, and required route services. No configuration-only or Boolean bypass exists. The sample remains loopback-only and does not support reverse proxies or forwarded headers.
- Focused adapter and registry tests passed before the security milestone: 12 total. Current security milestone suite: 36 tests passed after implementation.

Relevant code is under src/AgentPlatform.Api/; frontend files are under web/; tests are under tests/AgentPlatform.Api.Tests/.

## Architecture diagram and implementation status

- The long-term architecture diagram is stored at `docs/architecture/diagrams/agent-platform-long-term-architecture.jpg` and linked from README and the system overview. Treat its future services and capabilities as planned architecture, not implemented code.
- Completed implementation increments: Milestone 1 local API/model vertical slice; Milestone 1A identity and authorization scaffold; Milestone 1B security boundary hardening. Current implementation includes the mock-backed agent API, optional Semantic Kernel abstraction, metadata/schema-only tool registry, reject-all authentication default, authorization checks, loopback enforcement, and synthetic in-memory ownership lookup.
- The three-repository plan remains: public Apache-2.0 provider-neutral `agent-platform-core` (React + TypeScript + Vite, .NET 10, Semantic Kernel abstraction, MCP boundary, custom schema-driven GenUI); future separate `agent-platform-openui`; future separate `solutions-advisory-copilot` with approved Azure and internal integrations. Neither future repository is to be created as part of this task.
- Go and Rust remain optional future specialized services and are not current dependencies.

## Latest handoff state

- Branch: `feature/solution-skeleton`.
- Pre-task verified HEAD: `488b2b79b9f6c0ecd4c18ded83ce25ae2e2a0760` (`docs: add long-term platform architecture diagram`); the SHA recorded in the pasted request differs by a few characters.
- Latest verified source/security baseline before this documentation-only change: `516787b80166f7e75cd83ddb623177a22c6f0686` (`security: harden trusted identity and network boundaries`). The current diagram/handoff commit is `docs: add long-term platform architecture diagram`; use `git log -1` for its full hash.
- At task start the branch matched `origin/feature/solution-skeleton`. This documentation proposal is intentionally not pushed.

## Remaining security limitations

- No production JWT/OIDC validator or identity provider is configured; the sample rejects all credentials.
- Resource ownership is synthetic and in-memory, not persistent authoritative production storage.
- `/api/health` is public.
- Reverse-proxy protection is not implemented; loopback binds only the API listener and is not a complete network boundary.
- Tool execution and MCP execution are disabled. GenUI rendering and persistence are also not implemented.
- Do not claim production readiness.

## Milestone 1C-A architecture proposal

- Proposed ADR-0010 recommends replacing the raw-token `IRequestIdentityValidator` and `RequestAuthenticationMiddleware` production path with ASP.NET Core standard authentication/authorization middleware and the standard JWT Bearer handler backed by fixed OIDC discovery configuration.
- Preserve provider-neutral application identity, authorization, and ownership contracts. A narrow HTTP-boundary mapper consumes only an authenticated principal; no provider-specific claims or framework identity objects flow into the application layer.
- The design specifies strict issuer/audience/signature/lifetime/algorithm checks, issuer-scoped tenant and permission mapping, JWKS rotation, fail-closed configuration, logging constraints, revocation limitations, and an ephemeral-key/local-metadata test matrix.
- ADR-0010 is Proposed and requires architectural review. No JWT code, NuGet package, authentication scheme, or token acceptance was added. Reject-all and loopback behavior remain active.

## Next recommended milestone

Review and resolve ADR-0010 deferred decisions before implementing Milestone 1C. After approval, implement the standard OIDC/JWT adapter, validated readiness proof, claim mapping, and local HTTP security tests incrementally. Keep reject-all and loopback defaults until the implementation and pre-listener binding tests pass. Do not make Entra ID mandatory.
## Current environment and validation

- The actual repository checkout is open in VS Code; verify its path before future work.
- .NET SDK 10.0.404 is available.
- `dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release` passed: 0 warnings, 0 errors.
- `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release` passed: 36 passed, 0 failed, 0 skipped.
- Node.js and npm are not installed, so the frontend build is pending.
- Preserve user-owned untracked files; do not add them unless the user asks.
- The normal sandboxed build initially failed to write under obj and reach NuGet. The authorized build/test commands completed when run with repository write and network access. Recheck current conditions.
- Current local work may include changes not yet committed; inspect git status and history rather than relying on this summary.

## Next work

1. Review and resolve ADR-0010 decisions before implementing the Milestone 1C OIDC/JWT adapter; no production validator is implemented.
2. Add authorization audit contracts and operational request limits before any tool executor.
3. Add MCP only at the tool integration boundary. Treat discovery as untrusted metadata until explicitly approved and registered.
4. Implement the custom schema-driven GenUI contract and renderer after the request flow is stable.
5. Update setup and roadmap documentation only when implementation and verification support the changes.

Keep work in small increments and commit directly to the feature branch. If verification is blocked, report the specific limitation and continue with independent work. Do not create PRs or merge.
