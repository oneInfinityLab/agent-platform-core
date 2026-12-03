# Development Setup

## Current status

The repository includes a minimal React + TypeScript + Vite frontend and a .NET 10 API with a health endpoint. This is a development shell, not an implemented agent runtime; provider adapters, MCP integration, authorization, persistence, and schema-driven GenUI will be added in later slices.

## Prerequisites

- Git.
- Node.js 20.19+ or 22.12+ and npm.
- .NET 10 SDK.
- A local model endpoint or hosted model API is optional; the current shell uses no external provider.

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

The endpoint validates non-empty messages up to 4,000 characters and returns a mock response. It has no authentication or external model integration yet; keep the API bound to localhost and use synthetic content.

Build the frontend with:

```sh
cd web
npm run build
```

## Local development principles

- Use synthetic data only.
- Keep secrets in user secrets or ignored local environment files.
- Do not commit local configuration, tokens, logs, prompts, or customer documents.
- Start with mock adapters so future tests run without external provider access.
- Review the architecture and security baseline before adding provider or tool integrations.

## Runtime support

The backend targets .NET 10 LTS, supported through November 2028. See [ADR-0007](../decisions/0007-upgrade-to-dotnet-10.md) for the decision.

## Next implementation boundaries

- Keep Semantic Kernel behind a replaceable orchestration abstraction.
- Add MCP only at the tool integration boundary, with explicit authorization.
- Keep the core provider-neutral and avoid Azure-specific core dependencies.
- Build the custom schema-driven GenUI contract and renderer; do not add an OpenUI dependency here.
- Keep future OpenUI and Solutions Advisory work in separate repositories.
