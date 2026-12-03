# Development Setup

## Current status

The repository contains a minimal React + TypeScript + Vite frontend and a .NET 10 API with a health endpoint and mock-backed agent request flow. An optional Semantic Kernel chat completion adapter implements the provider-neutral model contract. The API still uses the mock provider by default; no provider connector, authentication, tool execution, MCP integration, persistence, or schema-driven GenUI is included.

## Prerequisites

- Git.
- Node.js 20.19+ or 22.12+ and npm.
- .NET 10 SDK.
- NuGet access to restore the Semantic Kernel abstractions package.

## Run locally

Start the API in one terminal:

```sh
dotnet run --project src/AgentPlatform.Api/AgentPlatform.Api.csproj -- --urls http://localhost:5080
```

Start the frontend in another terminal:

```sh
cd web
npm install
npm run dev
```

Open the local URL printed by Vite. The frontend proxies `/api` requests to the API at `http://localhost:5080`; the status indicator should report whether the health endpoint responds.

Submit a message to the local mock provider:

```sh
curl -X POST http://localhost:5080/api/agent/responses \
  -H "Content-Type: application/json" \
  -d '{"message":"Hello from the local shell"}'
```

The endpoint validates non-empty messages up to 4,000 characters and returns a mock response. It has no authentication or tool execution; keep the API bound to localhost and use synthetic content.

Build the frontend with:

```sh
cd web
npm run build
```

Run backend tests with:

```sh
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
```

## Semantic Kernel adapter

`SemanticKernelModelProvider` adapts an `IChatCompletionService` to the provider-neutral `IModelProvider` contract. The host must provide and configure its chosen Semantic Kernel chat completion connector, then register `SemanticKernelModelProvider` as `IModelProvider`. The core repository does not select a model vendor or include a connector. The sample API continues to register `MockModelProvider` by default.

Do not expose Semantic Kernel types in public request/response contracts. Keep provider credentials in user secrets or ignored local environment files.

## Local development principles

- Use synthetic data only.
- Keep secrets in user secrets or ignored local environment files.
- Do not commit local configuration, tokens, logs, prompts, or customer documents.
- Start with mock adapters so tests run without external provider access.
- Review the architecture and security baseline before adding provider or tool integrations.

## Runtime support

The backend targets .NET 10 LTS, supported through November 2028. See [ADR-0007](../decisions/0007-upgrade-to-dotnet-10.md) for the decision.

## Next implementation boundaries

- Keep Semantic Kernel behind a replaceable orchestration abstraction.
- Add MCP only at the tool integration boundary, with explicit authorization.
- Keep the core provider-neutral and avoid Azure-specific core dependencies.
- Build the custom schema-driven GenUI contract and renderer; do not add an OpenUI dependency here.
- Keep future OpenUI and Solutions Advisory work in separate repositories.
