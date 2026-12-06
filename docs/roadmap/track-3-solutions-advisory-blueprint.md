# Track 3 Blueprint — `solutions-advisory-copilot` (Derived from `agent-platform-core` v0.2.1)

**Purpose:** Define the clean Day-1 architecture and execution plan for the separate downstream enterprise repository (`solutions-advisory-copilot`, per [ADR-0004](../decisions/0004-three-repository-strategy.md)). Keep all company documents, customer RFP data, Entra ID tenant IDs, and internal connectors strictly inside that separate private repository—never in this public core.

---

## 1. Repository & Dependency Boundary

| Layer | Owned By | Notes |
|---|---|---|
| OIDC/JWT validation, `JwtPayloadClaimIntegrity`, `DenyByDefaultApplicationAuthorizer`, `ToolRegistry`, `McpApprovalWorkflow`, `AgentOrchestrator`, `IModelProvider`, `IConversationStore`, `IInferenceReceiptStore`, `IKnowledgeSearchStore`, allowlisted GenUI core | **`agent-platform-core` (`v0.2.1+`)** | Generic, Apache-2.0, provider-neutral |
| Enterprise IdP config (Entra ID / M1D), private knowledge connectors (SharePoint/Confluence/CRM), RFP & Security Questionnaire domain prompts (`v1`+), domain GenUI cards (citation matrix, risk table, proposal checklist), managed cloud hosting/IaC | **`solutions-advisory-copilot` (separate private repo)** | Consumes core contracts without modifying security invariants |

---

## 2. Core Presales / Solution Advisory Workflows to Build First

### Workflow A — Grounded RFP & Security Questionnaire Assistant (Week 2)
- **Ingestion:** Admin-only tenant/deal-scoped document ingestion (`POST /api/knowledge/documents` extended with PDF/DOCX/Markdown chunking + PostgreSQL `pgvector` embeddings).
- **Retrieval:** Mandatory SQL `WHERE tenant_id = @tenantId` filter before vector similarity ranking; automated cross-tenant canary test runs in CI on every PR.
- **Response & GenUI:** Cited structured response card (`cited-answer` GenUI schema v1.0) showing exact document IDs, section references, and the **Answer Receipt** (`AP-...` correlation ID, pinned model version, prompt version, token count, latency).

### Workflow B — Architecture Trade-Off & SOW Review (Week 3)
- **Versioned Domain Prompts:** Immutable `advisory-architecture-v1` and `rfp-security-v1` prompt templates with a golden-question evaluation suite gating every prompt or model upgrade.
- **Streaming UX:** Server-Sent Events (SSE) for responsive long-form advisory synthesis while preserving server-side receipt recording at completion.

### Workflow C — Approval-Gated External Actions (Week 4)
- **External MCP Client Adapter:** Connect to approved internal MCP servers (e.g., CRM opportunity lookup, proposal export) behind `ToolRegistry`, SSRF egress allowlists, per-tool timeouts, and durable PostgreSQL `EfApprovalStore` requiring separate-admin approval for write/export actions.

---

## 3. Production Hardening Checklist Before Enterprise Pilot

1. **Identity Portability (M1D):** Configure single-issuer Entra ID OIDC settings (`Authentication:Oidc`), explicit `app_permissions` allowlist, and extend `OidcOriginRestrictedHandler` to support an explicit JWKS host allowlist for cloud IdP endpoints.
2. **Reverse-Proxy Hosting ADR:** Replace loopback-only Kestrel reflection in `ApiNetworkBindingPolicy` with an ADR-backed `ForwardedHeaders` trusted-proxy policy for container/Kubernetes/App Service ingress.
3. **Distributed Usage Guard:** Swap `InMemoryTenantUsageGuard` behind `ITenantUsageGuard` to PostgreSQL or Redis for multi-instance per-tenant RPM and token budgets.
4. **Formal EF Core Migrations & Managed Secrets:** Generate EF Core migration bundles (`dotnet ef migrations bundle`) and move OpenAI/Azure OpenAI + PostgreSQL secrets into Azure Key Vault / managed identity.
5. **Supply-Chain CI:** Keep `.NET` vulnerability checks, add secret scanning (e.g., Gitleaks), and generate release SBOMs.
