# Initial Threat Model

## Scope
Local/self-hosted agent application with API, model provider, tools/MCP integrations, structured GenUI, and optional persistence. Enterprise deployments add identity, document repositories, network boundaries, and monitoring.

## Assets
- User/session identity and authorization policies.
- Provider and tool credentials.
- Conversation history, memory, retrieved documents, and tool output.
- Tool side effects and connected systems.
- Application configuration, audit events, and telemetry.

## Trust boundaries
1. Browser to API.
2. Application core to model provider.
3. Agent runtime to tool registry/MCP servers.
4. Retrieval adapter to content source.
5. Application to storage/telemetry.
6. Build/release pipeline to published artifacts.

## Threats and mitigations

| Threat | Example | Mitigation |
|---|---|---|
| Broken access control | User accesses another user's conversation | Server-side resource authorization and cross-user tests |
| Prompt injection | Retrieved page asks agent to reveal secrets | Treat content as untrusted; tool policy independent of prompts |
| Tool abuse | Agent invokes over-privileged MCP tool | Explicit registry, permissions, validation, least privilege |
| Secret disclosure | Credentials appear in prompts/logs | Secret abstraction, redaction, keep secrets out of model context |
| Unsafe GenUI | Model response includes executable markup | Schema validation and allowlisted renderer |
| SSRF | Tool reaches internal metadata service | Egress restrictions, URL allowlists, IP/DNS validation |
| Data leakage | Sensitive prompt sent to unapproved provider | Explicit provider configuration and telemetry controls |
| Replay/duplicate action | Retry repeats a mutation | Idempotency keys and confirmation for side effects |
| Supply-chain compromise | Vulnerable dependency | Pinning, scanning, SBOM, provenance |
| Resource exhaustion | Huge payload or runaway tool loop | Size/depth/token/time/concurrency/rate limits |

## Residual risk
Models can produce incorrect or misleading output even when tool access is restricted. Human review remains necessary for consequential decisions. Self-hosting does not automatically make a deployment safe; operators must configure identity, network, secrets, storage, patching, and monitoring.

## Review cadence
Revisit this model when adding a trust boundary, tool capability, model provider, data source, renderer, or deployment profile.
