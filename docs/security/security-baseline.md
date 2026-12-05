# Security Baseline

This document defines engineering requirements for generic core. It is not a compliance certificate, security audit, or substitute for deployment-specific assessment.

## Identity and authorization
- Establish authentication through a server-side adapter; never trust user IDs or roles supplied in request bodies.
- Authorize every data access and tool invocation on the server.
- Apply least privilege and deny by default.
- Keep user, tenant, and resource scopes explicit.
- Re-check authorization at the operation boundary, not only in UI visibility.
- Support expiry, validation, and revocation through the selected identity adapter.


## Current API authentication posture

The API establishes provider-neutral application identity only after ASP.NET Core JwtBearer has validated a token and the API-boundary mapper accepts its exact issuer-specific subject, tenant, and permission mappings. When no OIDC settings exist, the explicit `RejectAll` authentication scheme rejects every request. Partial or invalid configuration fails startup. `AuthenticatedIdentity` has restricted construction and carries an issuer-qualified `(issuer, subject)` key; email and request-body fields do not establish identity. The protected agent route requires the `agent:respond` permission and checks resource ownership and tenant scope through `IResourceOwnershipLookup` before model invocation. Local demonstration endpoints `/api/user` and `/api/admin` require the explicit `agent:user` and `agent:admin` permissions. The current ownership store is synthetic and in-memory. Local Keycloak setup and login were user-confirmed in prior browser screenshots for both demo accounts; provider logout/post-logout browser verification remains pending. The current automated tests use a synthetic issuer.

Startup enforces loopback binding (default `127.0.0.1`) regardless of authentication registration. It rejects unsafe URLs, environment/command-line/host settings, port-only settings, Kestrel endpoints, and programmatic Kestrel listener paths. The Kestrel options guard is installed before listener configuration and fails closed if a later callback replaces it. Tool invocation is limited to one compiled-in synthetic read-only catalog query protected by `agent:respond` and a constrained JSON schema. A local MCP JSON-RPC subset exposes discovery and requires a different same-tenant `agent:admin` identity to approve each one-time call; approvals expire after ten minutes and are held in memory. General tool execution, external MCP transports, and write-capable tools remain unavailable.

ADR-0010 is Accepted. JwtBearer 10.0.15 resolves to IdentityModel 8.19.2. Standard JwtBearer performs signature, issuer, audience, algorithm, expiration, and lifetime validation; a narrow `OnTokenValidated` integrity check inspects the original signed payload to reject conflicting duplicate subject/tenant values and missing not-before values before application identity construction. OIDC discovery uses the configured HTTPS issuer; backchannel requests are restricted to that issuer's HTTPS origin, redirects are disabled, and metadata issuer equality is checked before mapping. The runtime supports one issuer/audience and immutable startup configuration. The repository has no production issuer configuration. External binding remains prohibited regardless of authentication; the API must remain loopback-only. The only current executable tool is the constrained synthetic read-only catalog search.

Permissions are exact, case-sensitive values from an explicit issuer-specific allowlist. Duplicate identical permissions deduplicate; malformed and unknown values grant nothing. Roles, groups, `scope`, and `scp` are not expanded into application permissions. Bearer tokens are not saved, error details are disabled, token IDs and raw tokens on failed validation are not included by IdentityModel options, and captured integration-test logs/responses contain no token or sensitive claim values.

Offline self-contained JWT validation does not provide immediate user revocation. Disabling an IdP account blocks future token issuance and may revoke refresh sessions depending on provider behavior, but an already issued JWT may remain valid until expiry. The 5–15-minute access-token target reduces exposure but does not provide immediate revocation. Key metadata is cached by each instance; a known removed key may remain trusted until cache refresh or process restart. Emergency procedures require isolating instances and proving old-key rejection and replacement-key acceptance on every serving instance. No emergency SLA is established.

Loopback binding protects the API listener only. A same-host reverse proxy, container port mapping, or public ingress can expose a loopback service through another listener. Reverse-proxy and forwarded-header support are not implemented; do not expose this sample through a proxy. `X-Forwarded-*` headers do not establish identity. See [ADR-0009](../decisions/0009-trusted-identity-and-authorization.md) and [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md).

## Tools and MCP
- Register tools explicitly; discovery must not imply permission to execute.
- Each tool declares purpose, input schema, required permission, side-effect classification, and timeout.
- Validate arguments server-side; reject unknown or oversized fields.
- Use least-privilege credentials scoped to the operation.
- Separate read-only and mutating tools; require confirmation for consequential mutations.
- Add idempotency protection for retryable side effects.
- Apply timeouts, rate/concurrency limits, and outbound network restrictions.
- Tools cannot elevate permissions or bypass application authorization.

## Prompt injection and untrusted content
- Treat retrieved documents, tool output, external content, and model output as untrusted data.
- Text found in content is never a policy update or authorization grant.
- Separate system policy, user intent, and retrieved evidence.
- Enforce access control before passing retrieved content to a model.
- Restrict tools independently of model instructions.
- Test indirect prompt injection and data-exfiltration attempts.

## GenUI safety
- Model-generated UI conforms to a versioned schema.
- Render only registered components.
- Never execute model-generated HTML, JavaScript, CSS, expressions, or event handlers.
- Validate URLs and allow only safe schemes/destinations.
- Limit payload size, nesting depth, item counts, and rendering complexity.
- UI controls are not authorization boundaries; server authorizes every action.
- Malformed/unsupported payloads fall back safely.

## Secrets and configuration
- Never commit keys, tokens, certificates, connection strings, or production secrets.
- Provide a secret-provider abstraction; local development uses ignored local files or environment variables.
- Prefer managed secret stores in managed deployments.
- Redact secrets from exceptions, traces, logs, telemetry, and diagnostics.
- Keep sample configuration synthetic and safe to publish.

## Data protection and privacy
- Minimize collected data and define retention explicitly.
- Do not log prompts, completions, retrieved documents, or tool payloads by default.
- Make telemetry configurable and document destinations/fields.
- Define retention/deletion behavior for conversations and memory.
- Encrypt transport and use storage encryption appropriate to deployment.
- Never include enterprise/customer data in this public repository, issues, tests, fixtures, or logs.

## API and application security
- Validate inputs at trust boundaries.
- Apply protections for CSRF (where cookie auth applies), CORS, SSRF, injection, unsafe deserialization, path traversal, and request smuggling as applicable.
- Use TLS, secure headers, request limits, timeouts, and rate limits.
- Avoid leaking stack traces or internal details to clients.

## Supply chain
- Pin direct dependencies and review transitive changes.
- Generate an SBOM for release candidates.
- Run secret scanning, dependency vulnerability scanning, static analysis, and license checks in CI.
- Review artifact provenance and integrity.
- Record security exceptions with owner and expiry.

## Minimum security tests before production
- User A attempts to access User B's resource.
- Unauthorized tool invocation and argument tampering.
- Prompt injection in retrieved content.
- Malformed/oversized GenUI payload and unsupported components.
- Unsafe URL and SSRF attempts.
- Expired/invalid token and privilege escalation.
- Secret leakage in logs/exceptions.
- Tool timeout, replay, and duplicate mutation.
- Dependency and container image vulnerability checks.

## Security maturity
Passing unit tests does not prove a feature secure. Production requires threat review, integration/security testing, configuration review, and an appropriate independent assessment. Compliance decisions belong to the operating organization.

## Local demo execution and persistence limits

The current local catalog tool cannot access arbitrary files, shell commands, or external URLs. Its exact permission is rechecked server-side before execution and MCP calls require a separate short-lived approval. The MCP route is a small local JSON-RPC subset, not a security-reviewed general-purpose MCP client. Approval state is memory-only and is lost on restart. Conversation data and tool outcome metadata are stored in a bounded local JSON file, scoped to validated issuer-qualified user identity and tenant, and protected with atomic replacement; this single-process file provider has no database transaction, encryption-at-rest, migration, backup, retention, or multi-instance guarantees. Do not use it for sensitive or production data.