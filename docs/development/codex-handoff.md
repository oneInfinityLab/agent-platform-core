# Codex Project Handoff

This file records the project decisions and current work state from prior conversations so a new Codex chat can resume without relying on the original chat transcript. Read this file together with the linked repository documents before editing.

## Repository and project purpose

- Repository: `oneInfinityLab/agent-platform-core`
- Public generic agent platform foundation, licensed Apache-2.0.
- Keep this repository provider-neutral and suitable for local/self-hosted use.
- This is the generic core, not the future enterprise Solutions Advisory implementation.

## Accepted architecture decisions

- Frontend: React + TypeScript + Vite.
- Backend: .NET 10 LTS. ADR-0007 supersedes the .NET 8 target recorded in ADR-0006 because .NET 8 reached end of support in November 2026.
- Semantic Kernel may be used behind an internal orchestration abstraction. Do not expose Semantic Kernel types through public request/response contracts.
- MCP belongs at the tool integration boundary.
- GenUI is a custom schema-driven renderer with a component allowlist and validation.
- Do not add OpenUI as a dependency to this repository.
- Do not add Azure-specific dependencies to the generic core.
- Future tracks remain separate repositories: an OpenUI variant and Solutions Advisory. Do not create either repository now.
- Do not place company/customer data, internal endpoints, proprietary configuration, or secrets in this public repository.

See [README](../../README.md), [architecture](../architecture/system-overview.md), [security baseline](../security/security-baseline.md), and [architecture decisions](../decisions/README.md).

## Branch and commit workflow

- `main` is the stable baseline.
- `develop` is the integration branch. It was initialized from `main`; documentation conventions were committed to `develop`.
- Current work is on `feature/solution-skeleton`. It was based on `develop` at `b7c75d5b2694a0f53753fd5d8b0db3ea8c01e376`. Always inspect its current head and compare it with `develop` before acting. Do not reset or force-push newer work.
- Draft PR #1 was closed without merging. The user explicitly said not to work through PRs for now.
- Continue to commit directly to `feature/solution-skeleton`. Do not create/reopen/update PRs, merge into `develop`, or commit to `main` unless the user later instructs otherwise.
- Use Conventional Commit types: `feat`, `fix`, `security`, `docs`, `refactor`, `test`, `chore`, and `build`.
- Branch categories are `feature/<short-description>`, `bugfix/<short-description>`, `security/<short-description>`, `docs/<short-description>`, and `chore/<short-description>`.

See [branching and commit conventions](branching-and-commits.md) and [contributing](../../CONTRIBUTING.md).

## Implemented on `feature/solution-skeleton`

- Minimal React + TypeScript + Vite frontend with an API health indicator.
- .NET 10 Web API health endpoint.
- Provider-neutral `IModelProvider` interface and a local `MockModelProvider`.
- `AgentRequest` and `AgentResponse` contracts.
- `IAgentOrchestrator` abstraction and a simple orchestrator that delegates to the model provider.
- `POST /api/agent/responses`, which rejects empty messages and messages longer than 4,000 characters, and returns a mock response.
- Optional `SemanticKernelModelProvider` adapter using the Semantic Kernel abstractions package. A host must register its selected `IChatCompletionService`; the sample API continues to use the mock provider by default.
- Focused unit tests for prompt mapping, response content, cancellation token forwarding, and empty service results. Tests are authored but have not run because NuGet access is blocked in the current environment.
- Setup, README, and roadmap documentation describe the adapter and current verification status.

Relevant code is under `src/AgentPlatform.Api/`; frontend code is under `web/`; tests are under `tests/AgentPlatform.Api.Tests/`.

## Current limitations and validation status

- The API has no authentication, tool execution, MCP client, persistence, or GenUI. The Semantic Kernel adapter is implemented but unverified.
- Keep the API bound to localhost and use synthetic content. Do not expose unauthenticated tool execution.
- The current VS Code workspace is not a local checkout of this repository. The GitHub connection was used to inspect and commit to the feature branch.
- The attempted local clone failed because the environment could not connect to github.com:443.
- .NET SDK 10.0.404 is available. A prior mirror build of the API succeeded before adding the Semantic Kernel package. The current build/test attempt cannot restore packages: NuGet access to `api.nuget.org:443` is blocked (`NU1301`), so the updated API and test project have not been compiled or tested.
- Node.js and npm are unavailable in the current environment; the frontend build could not be run.
- Check the current environment and branch state rather than assuming these limitations remain.

## Next work

1. Inspect current branch status and read the README, CONTRIBUTING, architecture, security baseline, roadmap, setup, branching guide, and ADRs 0001–0007.
2. When repository and NuGet access are available, run `dotnet build --configuration Release` and `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release`. Install/use Node.js and npm to build the frontend.
3. Fix any restore/build/test failures before implementing more features.
4. Design an explicit tool registry with schemas, permissions, side-effect classification, timeouts, and bounded execution. Do not expose execution until server-side authorization exists.
5. Add MCP only at the tool integration boundary; discovery must never grant execution permission.
6. Implement the custom schema-driven GenUI contract and renderer after the request flow is stable.
7. Update roadmap checkboxes only for implemented and verified capabilities.

Keep work in small increments and commit directly to the feature branch. If tools or network access block verification, state the exact limitation and continue with independent work. Do not create PRs or merge unless the user explicitly changes that instruction.
