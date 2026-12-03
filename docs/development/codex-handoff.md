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
- GenUI is custom and schema-driven, with validation and an allowed component registry.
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

1. Keep the host fail-closed until a separately designed identity adapter and permission/tenant lifecycle are explicitly approved. No JWT or production identity integration is included.
2. Add authorization audit contracts and operational request limits before any tool executor.
3. Add MCP only at the tool integration boundary. Treat discovery as untrusted metadata until explicitly approved and registered.
4. Implement the custom schema-driven GenUI contract and renderer after the request flow is stable.
5. Update setup and roadmap documentation only when implementation and verification support the changes.

Keep work in small increments and commit directly to the feature branch. If verification is blocked, report the specific limitation and continue with independent work. Do not create PRs or merge.
