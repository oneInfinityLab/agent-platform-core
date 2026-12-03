# ADR-0009: Trusted identity context and deny-by-default authorization
- Status: Accepted
- Date: 2026-12-03

## Context

The API had no authentication or authorization boundary. Tool metadata and argument validation do not establish who is calling or whether a requested operation is permitted. The API must remain provider-neutral, and no production identity provider has been selected. Until a trusted server-side authentication adapter exists, the sample service must fail closed and remain reachable only through loopback.

## Decision

- Establish a request-scoped, provider-neutral `AuthenticatedIdentity` only from an `IRequestIdentityValidator` processing a bearer credential in server middleware. Request payload fields never establish identity, tenant, role, or permission.
- Ship a reject-all validator as the default. A future identity provider must be explicitly integrated behind the interface and grant only validated permissions.
- Require `IApplicationAuthorizer` to approve the `agent:respond` operation inside the orchestration service, before calling a model provider. The policy denies missing identities, missing permissions, owner mismatches, and tenant mismatches. Resource-aware application operations must pass explicit resource scope to this boundary.
- Enforce loopback binding while no trusted adapter is configured. Unspecified binding is explicitly set to `127.0.0.1`; wildcard, external, ports-only, and incomplete Kestrel endpoint configurations fail startup. A configuration flag alone cannot authorize external binding.
- Keep tool execution and MCP execution disabled. Their future operation boundaries must use server-side authorization independently of UI visibility or tool discovery.
- Do not select or require Azure Entra ID or another production identity provider in this decision.

## Consequences

- The sample agent endpoint returns unauthorized with the default validator. Local development remains bound to loopback.
- A host that integrates trusted authentication must deliberately wire its validator and make an explicit deployment decision before allowing non-loopback binding.
- The current permission and owner/tenant policy is a minimal application boundary, not a complete enterprise authorization system. Production identity, policy administration, revocation, auditing, and deployment review remain future work.
- Tests cover unauthenticated and unauthorized requests at the policy/middleware boundary, resource scope, payload spoofing resistance, and unsafe binding.
