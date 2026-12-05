# Agent Platform Core

A provider-neutral, extensible foundation for secure AI agent applications and ecosystems. Designed to run locally and self-hosted first, while keeping enterprise integrations composable and optional.

> **Status:** Development shell with a React frontend, .NET API, and provider-neutral orchestration backed by a local mock model. An optional Semantic Kernel chat completion adapter, immutable tool metadata registry, constrained input validation, and a deny-by-default trusted identity/authorization boundary are implemented. Milestone 1C adds ASP.NET Core JwtBearer/OIDC discovery for one deployment-configured issuer and audience; absent OIDC settings, the explicit `RejectAll` scheme rejects every credential. No production issuer is configured in this repository. Resource ownership uses synthetic in-memory data. Tool execution, MCP execution, and GenUI are not implemented. Reverse-proxy support is out of scope; the listener remains loopback-only.

## Goals

- Reusable agent platform, not a single-purpose chatbot.
- Provider-neutral core independent of cloud, model, identity, storage, and renderer vendors.
- Agent orchestration, tools, MCP integration, context/memory abstractions, and structured Generative UI (GenUI).
- Secure defaults, explicit authorization, safe tool execution, and supply-chain hygiene.
- Local/self-hosted operation without an Azure subscription.
- Optional enterprise adapters behind stable contracts.

## Architecture at a glance

```mermaid
flowchart TB
  subgraph CORE["Agent Platform Core"]
    AG["Agent Runtime & Orchestration"]
    MCP["MCP / Tool Registry"]
    CTX["Context & Memory Contracts"]
    POL["Policy & Authorization Boundary"]
    GEN["GenUI Contracts & Schema Validation"]
  end
  subgraph ADAPTERS["Adapter Boundary"]
    P["Provider-neutral adapters\nModels · Storage · Identity · Tools"]
    E["Optional enterprise adapters\nCloud AI · Enterprise Identity · Business Data · Observability"]
  end
  subgraph UI["Presentation Layer"]
    R["Custom schema-driven GenUI renderer"]
    O["Future renderer integrations (separate variants)"]
  end
  AG --> MCP
  AG --> CTX
  AG --> POL
  AG --> GEN
  P <--> CORE
  E <--> CORE
  GEN --> R
  GEN -. renderer-neutral contract .-> O
```

See [System Architecture](docs/architecture/system-overview.md).

## Initial technology direction

| Area | Direction | Portability rule |
|---|---|---|
| Frontend | React + TypeScript + Vite | Consumes versioned contracts |
| Backend | .NET 10 Web API | Core avoids cloud SDK dependencies |
| Agent orchestration | Semantic Kernel behind an abstraction | Replaceable orchestration adapter |
| Tool connectivity | Independent MCP integration layer | Explicit allowlisted capabilities |
| GenUI | Custom schema-driven renderer | Validated component registry; no generated executable code |
| AI | Pluggable model-provider interface | Local and hosted providers |
| Storage | Provider-neutral interfaces | Local implementation for development |
| Enterprise | Optional adapters | Not required for generic core |

The API uses the mock provider by default. The optional Semantic Kernel adapter consumes a host-registered chat completion service; this repository does not include a vendor connector. A local-only Keycloak realm, OIDC PKCE frontend, and explicit user/admin authorization demo are included. User-confirmed browser screenshots verify login, API connectivity, expected user/admin authorization, and permitted mock-agent requests for both demo accounts; logout and post-logout rejection remain pending. See [Development Setup](docs/development/setup.md).

## Current implementation and long-term plan

The architecture image below describes the **intended long-term platform**, not a claim that every box is implemented. Today, this repository contains the React + TypeScript + Vite frontend, .NET 10 API and mock agent flow, provider-neutral model abstraction and optional Semantic Kernel adapter, tool metadata/schema validation, and a fail-closed authorization boundary. JwtBearer/OIDC is implemented for one explicitly configured HTTPS issuer/audience, while the no-configuration default is `RejectAll`. The API exposes a public liveness endpoint and remains loopback-only. Local demo endpoints exercise explicit user/admin permissions. User-confirmed browser screenshots verify both accounts and permitted mock-agent requests; logout and post-logout rejection remain pending. Resource ownership is synthetic and in-memory.

No production issuer or deployment-specific claim map is configured here. Persistent ownership storage, tool execution, MCP execution, and the schema-driven GenUI renderer are not implemented. Reverse-proxy protection is not implemented, and loopback binding is not a complete network security boundary if a local proxy, container mapping, or host ingress exposes the API. Go and Rust remain optional future specialized services, introduced only if a clear need justifies them.

### Long-term architecture diagram

![Long-term Agent Platform architecture plan](docs/architecture/diagrams/agent-platform-long-term-architecture.jpg)

This is a planning diagram. OpenUI belongs in the separate future repository; it is not a dependency or implementation in this core. Azure and internal integrations belong only in the separate future enterprise implementation.

## Three-repository strategy

1. **`agent-platform-core`:** public Apache-2.0 provider-neutral core using React + TypeScript + Vite and .NET 10, with Semantic Kernel behind an abstraction, an MCP integration boundary, and custom schema-driven GenUI contracts. Tool/MCP execution and GenUI rendering remain planned capabilities.
2. **Future `agent-platform-openui`:** separate OpenUI implementation based on generic contracts. OpenUI is not a dependency here. Do not create the repository yet.
3. **Future `solutions-advisory-copilot`:** separate enterprise implementation derived from this generic core, with approved Azure and internal integrations. Do not create the repository yet.

Never put company documents, customer data, internal endpoints, proprietary configuration, or credentials in this public repository.

## Security

Security is a design requirement, not a compliance certification. Actual compliance depends on deployment, data, organization policies, and operational controls.

- [Security baseline](docs/security/security-baseline.md)
- [Initial threat model](docs/security/threat-model.md)
- [ADR-0009: trusted identity and authorization](docs/decisions/0009-trusted-identity-and-authorization.md)
- [Security reporting](SECURITY.md)

## Documentation

- [Architecture](docs/architecture/system-overview.md)
- [Architecture Decision Records](docs/decisions/README.md)
- [Roadmap](docs/roadmap/README.md)
- [Development setup](docs/development/setup.md)
- [End-to-end local demo guide](docs/demo/END-TO-END-DEMO-GUIDE.md) — walkthrough and M6 acceptance checklist; update with verified evidence after the live demo.
- [Branching and commit conventions](docs/development/branching-and-commits.md)
- [Contributing](CONTRIBUTING.md)

## License

[Apache License 2.0](LICENSE)
