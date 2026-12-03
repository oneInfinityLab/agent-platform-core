# Development Setup

## Current status

The repository contains a minimal React + TypeScript + Vite frontend and a .NET 10 API with a health endpoint and mock-backed agent response flow. The API uses the mock model provider by default, but its reject-all identity validator returns 401 for every agent response request. No bearer token is accepted until a trusted validator is deliberately registered. There is no production identity provider, tool execution, MCP execution, persistence, or schema-driven GenUI.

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

Open the local URL printed by Vite. The Vite development server proxies `/api` requests to the API at `http://localhost:5080`; this local development proxy is not production reverse-proxy support. The status indicator should report whether the public health endpoint responds.

The following request demonstrates the current fail-closed behavior; it returns `401 Unauthorized` because the sample host rejects every credential:

```sh
curl -i -X POST http://localhost:5080/api/agent/responses \
  -H "Content-Type: application/json" \
  -d '{"message":"Hello from the local shell"}'
```

The request body is validated, but it will not reach the model provider without a trusted identity carrying the `agent:respond` permission. A test-only validator exercises the authorized mock response path in the HTTP integration suite. Keep the API bound to loopback and use synthetic content.

Build the frontend with:

```sh
cd web
npm run build
```

Run backend tests with:

```sh
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
```


## Network boundary and reverse proxies

The API enforces loopback-only listening while the reject-all validator is active. This limits the process listener; it is not a complete network security boundary. A same-host reverse proxy can expose a loopback service through its own external listener. Reverse-proxy integration and forwarded-header handling are out of scope and unsupported here. Do not publish the sample API through a proxy, container port mapping, or other public ingress. `X-Forwarded-*` headers do not establish identity and are not consumed by the API.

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
