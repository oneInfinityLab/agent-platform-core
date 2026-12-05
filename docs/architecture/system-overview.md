# System Architecture

## Architectural intent

Agent Platform Core is a reusable foundation for AI agents and tool-using workflows. It must run without Azure and must not require OpenUI. Provider-specific and enterprise integrations are optional adapters around stable core contracts.

Design priorities:
- portability across local, self-hosted, and enterprise deployments;
- explicit security and authorization boundaries;
- replaceable orchestration, model, storage, identity, and presentation implementations;
- versioned frontend/backend contracts;
- incremental, testable vertical slices.

## Logical architecture

```mermaid
flowchart TB
  subgraph PRESENTATION["Presentation Layer"]
    WEB["React + TypeScript + Vite"]
    GENUI["Schema-driven GenUI Renderer"]
    WEB --> GENUI
  end

  subgraph CORE["Agent Platform Core"]
    API["Application API"]
    APP["Application Use Cases"]
    AGENT["Agent Runtime & Orchestration Port"]
    TOOL["Tool Registry & Invocation"]
    MCP["MCP Client Boundary"]
    CONTEXT["Conversation / Context / Memory Ports"]
    POLICY["Authentication Context + Authorization Policies"]
    CONTRACTS["Versioned API & GenUI Contracts"]
    API --> APP
    APP --> AGENT
    AGENT --> TOOL
    TOOL --> MCP
    APP --> CONTEXT
    APP --> POLICY
    APP --> CONTRACTS
  end

  subgraph PROVIDERS["Provider-neutral Adapters"]
    MODEL["Model Provider Adapters"]
    STORE["Storage Adapters"]
    IDENTITY["Local / Self-hosted Identity"]
    TOOLS["Local and External Tool Adapters"]
  end

  subgraph ENTERPRISE["Optional Enterprise Adapters"]
    CLOUDMODEL["Managed Cloud AI"]
    ENTERPRISEID["Enterprise Identity"]
    DATA["Enterprise Content / Business Systems"]
    OBS["Enterprise Observability"]
  end

  WEB --> API
  GENUI <--> CONTRACTS
  AGENT <--> MODEL
  CONTEXT <--> STORE
  POLICY <--> IDENTITY
  POLICY <--> ENTERPRISEID
  TOOL <--> TOOLS
  AGENT <--> CLOUDMODEL
  APP <--> DATA
  APP <--> OBS
```

The diagram is conceptual; arrows show intended boundaries, not necessarily implemented connectors.

## Long-term architecture plan

![Long-term Agent Platform architecture plan](diagrams/agent-platform-long-term-architecture.jpg)

This image describes the intended platform, not the current implementation. It includes planned identity, tools, MCP, GenUI, persistence, deployment, and optional services. OpenUI is a separate future implementation, not a core dependency. Go and Rust remain optional future specialized services.

## Implemented today versus intended

**Implemented in this repository:** React + TypeScript + Vite frontend; .NET 10 health and mock-backed agent API; provider-neutral `IModelProvider` with a mock provider and optional Semantic Kernel adapter; immutable tool metadata and constrained schema validation; standard ASP.NET Core JwtBearer/OIDC discovery for one deployment-configured HTTPS issuer and audience; explicit reject-all authentication when OIDC settings are absent; deny-by-default authorization; loopback binding enforcement; and an immutable in-memory resource ownership lookup. The health endpoint is public and liveness-only. No real issuer or deployment claim map is configured in this repository.

**Current limited demo capabilities:** one authenticated, read-only synthetic catalog tool; a same-tenant administrator approval-gated local MCP JSON-RPC subset; one versioned catalog-results GenUI renderer; and a local owner/tenant-scoped JSON conversation store. **Not implemented:** general MCP client interoperability, arbitrary/dynamic tool execution, broad GenUI components/actions, relational persistence/migrations, persistent authoritative resource ownership, production issuer configuration, proxy protection, and operational deployment. No production readiness is claimed.

## Core and adapter rules

### Core owns
- application use cases and workflows;
- agent runtime abstractions and orchestration policies;
- tool registration and invocation policy;
- authentication context and authorization decisions;
- conversation/context contracts;
- versioned API and GenUI contracts;
- validation, error handling, and audit event contracts.

### Adapters own
- SDK-specific model/orchestration integrations;
- MCP transport implementation;
- persistence and caching implementations;
- identity-provider integrations;
- enterprise content retrieval;
- telemetry exporters and hosting integrations.

The core depends on abstractions, not concrete cloud SDKs.

## GenUI contract

The model may propose a structured UI response. Server and client validate it against a versioned schema and registered component catalogue.

Initial component families may include concise answers with citations, expandable explanations, lists/tables/comparisons, checklists, decision trees, constrained diagrams, and charts with validated data.

The renderer must not accept arbitrary HTML, JavaScript, CSS, expressions, event handlers, or unsafe URL schemes. Tool calls are separate server-authorized operations; a UI component is never an authorization boundary.

OpenUI may be evaluated separately as an alternative renderer. Core contracts must remain renderer-neutral.

## Request lifecycle

1. Client sends a request with authenticated session context.
2. API validates request shape and establishes authorization context.
3. Application use case selects an agent and permitted capabilities.
4. Retrieval and tool operations enforce authorization at the data/tool boundary.
5. Agent orchestration produces a response and optional structured UI payload.
6. Server validates response contracts and records redacted audit events.
7. Client validates the schema and renders registered components only.
8. Feedback/telemetry follow explicit privacy settings.

## Deployment profiles

| Profile | Purpose | Dependencies |
|---|---|---|
| Local development | Developer workstation, synthetic data | Local runtime, mock/provider endpoint, local storage |
| Self-hosted | Individual/team deployment | Operator-managed identity, model endpoint, storage, network controls |
| Enterprise | Organization-managed deployment | Approved identity, model/data services, audit/monitoring, policies |

No profile should silently enable external telemetry or send user content to a third party.

## Repository separation

1. **`agent-platform-core`:** public Apache-2.0 provider-neutral core; React + TypeScript + Vite; .NET 10; Semantic Kernel behind an abstraction; MCP boundary; custom schema-driven GenUI. Execution and rendering remain future capabilities where noted above.
2. **Future `agent-platform-openui`:** separate OpenUI implementation. OpenUI is not a core dependency. Do not create this repository yet.
3. **Future `solutions-advisory-copilot`:** separate enterprise implementation derived from the generic core, with approved Azure and internal integrations. Do not create it yet. Keep company data, secrets, internal connectors, and settings out of this public core.

Go and Rust remain optional future specialized services, not current core requirements.

## Architecture change process

Changes to core boundaries, public contracts, authorization, persistence guarantees, provider abstractions, or GenUI schema require an ADR. See [ADRs](../decisions/README.md).
