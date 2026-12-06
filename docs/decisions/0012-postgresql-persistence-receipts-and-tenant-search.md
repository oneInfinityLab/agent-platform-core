# ADR-0012: PostgreSQL persistence, durable approvals, inference receipts, and tenant-scoped search

- Status: Accepted
- Date: 2026-12-06

## Context

`agent-platform-core` previously stored conversations in a single-process JSON file (`JsonFileConversationStore`), approvals in an in-memory dictionary (`McpApprovalWorkflow`), resource ownership in an immutable in-memory map (`InMemoryResourceOwnershipLookup`), and catalog search over 3 compiled-in tuples (`ReadOnlyToolExecutor`). Those demo implementations lose approval state on restart, cannot scale across multiple instances, provide no durable answer receipts, and do not exercise real tenant-filtered data retrieval.

## Decision

1. **Relational persistence with EF Core + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`):**
   - Introduce `AgentPlatformDbContext` backing five core aggregates:
     - `Conversations`, `ConversationMessages`, and `ConversationToolExecutions` (`EfConversationStore : IConversationStore`)
     - `ResourceOwnerships` (`EfResourceOwnershipLookup : IResourceOwnershipLookup`)
     - `McpApprovals` (`EfApprovalStore : IApprovalStore`) with atomic single-use consumption (`ExecuteUpdateAsync` / transactional check-and-set on `Consumed = false`)
     - `InferenceReceipts` (`EfInferenceReceiptStore : IInferenceReceiptStore`) storing `CorrelationId`, `TenantId`, `OwnerUserId`, `ConversationId`, `ModelProvider`, `PinnedModelId`, `ResolvedModelVersion`, `PromptVersion`, `PromptTokens`, `CompletionTokens`, `LatencyMs`, and `CreatedAt`
     - `KnowledgeDocuments` (`EfKnowledgeSearchStore : IKnowledgeSearchStore`) with mandatory SQL-level `TenantId` filtering enforced from the authenticated identity context
2. **Opt-in configuration with safe local fallback:**
   - Add a loopback-bound `postgres` service (`postgres:17-alpine`) with healthcheck and named volume `postgres-data` to `compose.yaml`.
   - When `Persistence:Provider` is absent or `LocalFile`, keep the existing zero-database local file/in-memory providers so unconfigured local runs and synthetic unit tests continue without external services.
   - When `Persistence:Provider` is `PostgreSQL`, fail closed at startup unless `ConnectionStrings:AgentPlatform` is supplied.
3. **Tenant-scoped retrieval and canary verification:**
   - `ReadOnlyToolExecutor` delegates `"catalog.search"` to `IKnowledgeSearchStore.SearchAsync(identity.TenantId, query, ...)`. Tenant isolation is enforced in the data layer, never by prompts or request payloads.
   - Automated tests verify relational persistence and include a cross-tenant canary test ensuring a Tenant A canary document is never returned to Tenant B.

## Consequences

- Approvals, conversations, ownership, and answer receipts survive API restarts and support multi-instance deployments when PostgreSQL is configured.
- Unit and integration tests exercise real relational SQL via EF Core SQLite in-memory connections without requiring Docker in CI, while local/self-hosted deployments target PostgreSQL via `Npgsql`.
- Full production database operations (managed backups, encryption-at-rest key rotation, formal EF migration bundles) remain deployment-profile responsibilities.
