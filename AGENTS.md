# AGENTS.md — Engineering & Architecture Guardrails

## 1. Context Hygiene (L1 Cache Rule)
- **Never bulk-read the codebase.** Before editing, inspect only the exact target files, their direct type interfaces, and relevant tests.
- If a task spans more than 3 files, run the `scout-context` skill first to map symbol definitions before modifying code.
- When designing, auditing, or modifying any UI/UX flow, run the `ux-psychology` skill first.

## 2. Module & Architecture Boundaries
- **500-Line Ceiling:** Keep every module/file under 500 lines. If a change pushes a file past 500 lines, split it into cohesive sub-modules with explicit exports first.
- **Explicit Edge Contracts:** All module boundaries, APIs, and cross-service payloads must use strict TypeScript interfaces, Zod schemas, or typed C# DTOs—no `any` or implicit runtime shapes.
- **Zero Hidden Global State:** Pass dependencies and configuration explicitly via function arguments or constructors. Avoid module-level mutable singletons.

## 3. Verification Harness (Definition of Done)
Do not consider any task complete until all automated checks pass locally:
- **Typecheck / Build:** `dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release` and `npm --prefix web run build` (`tsc --noEmit && vite build`)
- **Unit & Integration Tests:** `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release` and `npm --prefix web test -- --run`
- **Contract / Security & Provisioning Checks:** `dotnet list src/AgentPlatform.Api/AgentPlatform.Api.csproj package --vulnerable --include-transitive` and `Invoke-Pester -Path 'scripts\tests\KeycloakDemoUserProvisioning.Tests.ps1' -EnableExit`
- **UI / E2E Smoke (if UI touched):** `npm --prefix web run build` and `npm --prefix web test -- --run`

## 4. Live Tooling & MCP
- Query live database schemas, logs, and API docs via configured MCP servers rather than guessing field names or error formats.
