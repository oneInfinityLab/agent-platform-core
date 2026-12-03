# ADR-0009: Trusted identity context and deny-by-default authorization
- Status: Accepted
- Date: 2026-12-03

## Context

The API needs a provider-neutral authentication boundary without selecting a production identity provider. The current sample must reject all credentials and remain loopback-only. The previous Boolean network-readiness override did not prove that a trusted validator or authorization-enforced route was registered. Resource ownership must come from application storage, and identity objects must only be established after trusted validation.

## Decision

- `IRequestIdentityValidator` returns validated identity data only after it accepts a bearer credential. `RejectAllRequestIdentityValidator` is the default and rejects every credential. No JWT validation, Entra ID, or other production identity provider is implemented by this decision.
- `AuthenticatedIdentity` has no public constructor. The request authentication middleware is the only application boundary that turns validator-approved claims into an application identity. Request JSON fields cannot create user, tenant, or permission claims.
- External binding readiness is derived from registered service capabilities: the effective identity validator must implement `ITrustedRequestIdentityValidator`, the effective authorizer must implement `ITrustedApplicationAuthorizer`, and the authentication middleware, context accessor, and orchestrator services must be registered. Without that pipeline, all configured `urls`, host URLs, port-only settings, and Kestrel endpoints must be loopback; absent binding configuration defaults to `127.0.0.1`. A configuration flag or forwarded header is not authentication.
- Resource authorization accepts a resource identifier from the request (the resource type is selected by application code). `IResourceOwnershipLookup` resolves owner and tenant from trusted application storage before the authorizer evaluates scope. The current implementation is an immutable in-memory store for local use and tests.
- The HTTP handler rejects missing identity and checks `agent:respond` and optional resource scope before invoking the orchestrator. The orchestration service independently repeats authorization before invoking the model provider.
- The sample host has no reverse-proxy or forwarded-header support. Loopback binding protects only the API listener; a same-host proxy or public ingress can expose it and must not be used with this sample.
- Tool and MCP execution remain disabled. Future execution paths must independently pass server-side authorization.

## Consequences

- Without an explicitly registered trusted validator, the agent response route always returns 401 and the API remains loopback-only. The health route remains public and contains only health status.
- HTTP integration tests exercise the Kestrel pipeline, authentication outcomes, body spoofing, authoritative resource lookup, model invocation behavior, binding configuration paths, and log redaction. Invalid validator exceptions are converted to unauthenticated requests without logging exception details.
- The in-memory ownership store is not persistence and must be replaced with an authoritative data source before using real resources.
- JWT signature, expiry, issuer, and audience validation, identity lifecycle/revocation, audit, operational network controls, and independent security review remain future work.
