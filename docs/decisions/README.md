# Architecture Decision Records

ADRs capture consequential choices and their context. Supersede accepted decisions with a new ADR rather than silently rewriting history.

| ADR | Decision | Status |
|---|---|---|
| [0001](0001-provider-neutral-core.md) | Provider-neutral core with optional adapters | Accepted |
| [0002](0002-schema-driven-genui.md) | Schema-driven GenUI with a component allowlist | Accepted |
| [0003](0003-openui-separate-variant.md) | Evaluate OpenUI in a separate repository | Accepted |
| [0004](0004-three-repository-strategy.md) | Three-repository evolution strategy | Accepted |
| [0005](0005-security-by-default.md) | Security-by-default baseline | Accepted |
| [0006](0006-initial-technology-direction.md) | Initial technology direction | Partially superseded |
| [0007](0007-upgrade-to-dotnet-10.md) | Upgrade backend to .NET 10 LTS | Accepted |
| [0008](0008-tool-registry-and-execution-boundary.md) | Define the tool registry and execution boundary | Accepted |
| [0009](0009-trusted-identity-and-authorization.md) | Trusted identity context and deny-by-default authorization | Partially superseded by ADR-0010 |
| [0010](0010-replaceable-oidc-authentication.md) | Replaceable single-issuer OIDC/JWT authentication policy | Accepted |
| [0011](0011-model-provider-receipts-and-prompt-versioning.md) | Model provider receipts, pinned versions, versioned prompts, and tenant usage guardrails | Accepted |
| [0012](0012-postgresql-persistence-receipts-and-tenant-search.md) | PostgreSQL persistence, durable approvals, inference receipts, and tenant-scoped search | Accepted |
| [0013](0013-reverse-proxy-and-forwarded-headers-policy.md) | Reverse-proxy hosting and ForwardedHeaders security policy | Accepted |

## ADR template

```markdown
# ADR-NNNN: Title
- Status: Proposed | Accepted | Superseded
- Date: YYYY-MM-DD

## Context
## Decision
## Consequences
```
