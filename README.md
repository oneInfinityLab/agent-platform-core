# Agent Platform Core

A provider-neutral, extensible foundation for secure AI agent applications and ecosystems. Designed to run locally and self-hosted first, while keeping enterprise integrations composable and optional.

> **Status:** Milestone 1C was released as **v0.1.0**. The release provides a React frontend, .NET API, provider-neutral orchestration backed by a local mock model, an optional Semantic Kernel adapter, immutable tool metadata, constrained input validation, and a deny-by-default identity/authorization boundary. ASP.NET Core JwtBearer/OIDC discovery supports one explicitly configured issuer and audience; without OIDC settings, the explicit `RejectAll` scheme rejects every credential. No production issuer is configured in this repository. Resource ownership remains synthetic and in-memory. Since v0.1.0, the branch has added a narrowly allowlisted read-only synthetic catalog tool, a local approval-gated MCP JSON-RPC subset, and one versioned catalog-results GenUI renderer. These are demo capabilities, not general tool/MCP support. Reverse-proxy support is out of scope; the listener remains loopback-only.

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

The API uses the mock provider by default. The optional Semantic Kernel adapter consumes a host-registered chat completion service; this repository does not include a vendor connector. A local-only Keycloak realm, OIDC PKCE frontend, and explicit user/admin authorization demo are included. User-confirmed browser screenshots verify login, API connectivity, expected user/admin authorization, and permitted mock-agent requests for both demo accounts. Automated tests verify application-local session clearing and that a protected request without a session is not sent; live browser verification that Keycloak's identity-provider session ends, followed by post-logout and fresh-login checks for both accounts, remains pending. A previously issued self-contained JWT may remain valid to the API until expiry. See [Development Setup](docs/development/setup.md) and the [local validation checklist](docs/local-keycloak-validation-checklist.md).

## Current implementation and long-term plan

The architecture image below describes the **intended long-term platform**, not a claim that every box is implemented. Today, this repository contains the React + TypeScript + Vite frontend, .NET 10 API and mock agent flow, provider-neutral model abstraction and optional Semantic Kernel adapter, tool metadata/schema validation, one authorized synthetic read-only catalog tool, a local approval-gated MCP JSON-RPC subset, one allowlisted GenUI component, and an initial owner/tenant-scoped JSON conversation store. JwtBearer/OIDC is implemented for one explicitly configured HTTPS issuer/audience, while the no-configuration default is `RejectAll`. The API exposes a public liveness endpoint and remains loopback-only even when OIDC is configured. Local demo endpoints exercise explicit user/admin permissions. User-confirmed browser screenshots verify both accounts and permitted mock-agent requests. Automated local logout coverage passes; live Keycloak identity-provider logout and post-logout browser checks remain pending. Resource ownership is synthetic and in-memory.

No production issuer or deployment-specific claim map is configured here. Authoritative resource ownership remains synthetic and in-memory. Conversation history now has an owner/tenant-scoped local JSON-file provider (not a relational database); a single catalog tool is executable only after explicit API authorization; the local MCP subset requires a different same-tenant administrator approval; and the custom GenUI renderer currently allows only `catalog-results` schema version `1.0`. External MCP client interoperability and broader GenUI components are not implemented. Reverse-proxy protection is not implemented, and loopback binding is not a complete network security boundary if a local proxy, container mapping, or host ingress exposes the API. Go and Rust remain optional future specialized services, introduced only if a clear need justifies them.

Milestone 1C is released as [v0.1.0](https://github.com/oneInfinityLab/agent-platform-core/releases/tag/v0.1.0). Milestone 1D is documented in [the roadmap plan](docs/roadmap/milestone-1d-identity-provider-portability.md); its first code increment is synthetic contract/test coverage only. No Entra runtime integration or multi-issuer support is included.

### Long-term architecture diagram

![Long-term Agent Platform architecture plan](docs/architecture/diagrams/agent-platform-long-term-architecture.jpg)

This is a planning diagram. OpenUI belongs in the separate future repository; it is not a dependency or implementation in this core. Azure and internal integrations belong only in the separate future enterprise implementation.

## Three-repository strategy

1. **`agent-platform-core`:** public Apache-2.0 provider-neutral core using React + TypeScript + Vite and .NET 10, with Semantic Kernel behind an abstraction, an MCP integration boundary, and custom schema-driven GenUI contracts. Only the constrained local catalog tool, local approval-gated MCP JSON-RPC subset, and one allowlisted GenUI component are implemented; general tool/MCP execution and the full GenUI roadmap remain planned.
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

## Current implementation status (2026-12-05)

- M1D provider portability: the first synthetic contract/test increment remains test-only; no Entra runtime support or multi-issuer mode was added.
- M2: `catalog.search` is a compiled-in read-only synthetic catalog tool. `/api/tools/invoke` validates the constrained schema and checks `agent:respond` before execution. It cannot access arbitrary files, shell commands, external networks, or mutate data.
- M3: `/api/mcp` implements a deliberately small local JSON-RPC `tools/list`/approval-gated `tools/call` subset. It is not yet an interoperable general-purpose MCP client/server transport. Approval is same-tenant, requires a different `agent:admin` identity, expires after ten minutes, is single-use, and is memory-only.
- M4: a `1.0` `catalog-results` GenUI contract is validated by an allowlisted React renderer. Unknown components and versions are rejected; broader forms, charts, actions, and model-generated UI are not implemented.
- M5: conversations, turns, and minimal tool execution outcome metadata persist in a bounded local JSON file with schema version 1 and atomic file replacement. This is single-process demo persistence, not a database, migration system, backup/retention policy, or production operations layer. Resource ownership still uses synthetic in-memory data.
- M6: not complete. API and Vite health endpoints return HTTP 200, but Keycloak TCP accepts a connection while OIDC discovery fails during TLS negotiation (`SEC_E_NO_CREDENTIALS` from Windows Schannel). Docker CLI is unavailable and no live browser end-to-end flow was run. Automated HTTP tests use a synthetic OIDC issuer and do not substitute for live Keycloak verification.
