# Development Setup

## Current status

The repository includes a minimal React + TypeScript + Vite frontend and a .NET 8 API with a health endpoint. This is a development shell, not an implemented agent runtime; provider adapters, MCP integration, authorization, persistence, and schema-driven GenUI will be added in later slices.

## Prerequisites

- Git.
- Node.js 20.19+ or 22.12+ and npm.
- .NET 8 SDK.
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

The project direction currently targets .NET 8. Microsoft support for .NET 8 ended on November 10, 2026. The target is retained to match the recorded project decision; plan a framework upgrade before using this skeleton in production.

## Next implementation boundaries

- Keep Semantic Kernel behind a replaceable orchestration abstraction.
- Add MCP only at the tool integration boundary, with explicit authorization.
- Keep the core provider-neutral and avoid Azure-specific core dependencies.
- Build the custom schema-driven GenUI contract and renderer; do not add an OpenUI dependency here.
- Keep future OpenUI and Solutions Advisory work in separate repositories.
