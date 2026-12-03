# ADR-0010: Replaceable OIDC/JWT authentication architecture
- Status: Proposed
- Date: 2026-12-04

## Context

Milestone 1A established provider-neutral identity and authorization contracts. Milestone 1B hardened the boundary: the shipped `RejectAllRequestIdentityValidator` rejects every credential, the API stays on loopback without trusted authentication, authorization defaults to deny, resource ownership comes from `IResourceOwnershipLookup`, request bodies cannot establish identity, and the model provider is not called before authorization. No production identity provider or JWT validation is implemented.

Milestone 1C needs a standards-based authentication adapter without coupling the generic core to Microsoft Entra ID or another issuer. It must retain application identity and authorization contracts while avoiding custom JWT parsing, signature validation, metadata retrieval, and key rotation logic. This ADR proposes the architecture only; it does not change runtime behavior or enable token acceptance.

## Considered options

### A. ASP.NET Core authentication middleware with the standard JWT Bearer handler

Use the framework authentication/authorization pipeline and its standards-based JWT Bearer handler configured for fixed OIDC authority and API audience values. Resolve discovery metadata and JWKS through the handler's OIDC configuration support. Map claims from the authenticated principal into the existing application identity contract at the HTTP boundary.

Advantages: standard validation behavior, established metadata and signing-key refresh behavior, framework-native 401/403 handling and policies, and less custom security-sensitive code. It is testable with local metadata/JWKS endpoints and ephemeral keys. The HTTP/framework types remain confined to the API adapter.

Tradeoff: the custom bearer-token validator and request authentication middleware must be replaced in the production path. Configuration and claim mapping still require careful validation and tests.

### B. Retain `IRequestIdentityValidator` and implement a JWT/OIDC adapter

Keep passing raw bearer strings to a custom adapter that uses standards-based token libraries for validation and OIDC discovery.

Advantages: small changes to the current seam and direct unit testing of a validator contract.

Tradeoffs: recreates responsibilities already provided by ASP.NET Core; makes it easier to mishandle challenge behavior, metadata caching, key refresh, validation options, and authentication events; risks keeping framework-independent contracts attached to a security-critical raw-token interface. A wrapper that simply delegates to the framework would duplicate authentication handling without a meaningful benefit.

## Decision

**Recommend option A for Milestone 1C implementation.** Use ASP.NET Core's standard authentication and authorization middleware with the standard JWT Bearer handler and OIDC discovery. Do not write a JWT parser, signature validator, metadata client, or token issuer.

Replace `RequestAuthenticationMiddleware` and the raw-token `IRequestIdentityValidator` production path with `UseAuthentication` and `UseAuthorization`. Keep `AuthenticatedIdentity`, `ValidatedIdentityData` (or an equivalent provider-neutral value), `IAuthenticationContextAccessor`, `IApplicationAuthorizer`, and authoritative resource lookup as application-facing contracts. Add a narrow API-boundary mapper that accepts only an already authenticated principal, checks required claims and configured mappings, and establishes the internal identity. Do not pass `ClaimsPrincipal`, `HttpContext`, JWT types, or issuer-specific SDK types into domain/application services. The mapper performs no token validation and must not accept an unauthenticated principal.

The default composition remains reject-all and loopback-only until the standard handler is explicitly configured and the real HTTP pipeline, startup validation, and network-readiness checks are verified. This ADR alone registers no scheme and accepts no token.

## Authentication contract

### Trusted issuer and API audience

- Configure trusted authorities and API audiences explicitly from operator-controlled configuration. Do not select an authority or metadata URL from an unvalidated token claim, request value, or tenant value.
- Use OIDC discovery for each explicitly configured issuer. Require HTTPS metadata and HTTPS JWKS retrieval outside isolated tests. Do not permit arbitrary metadata URLs or issuer wildcards.
- Validate exact issuer, intended API audience, signature, signing key, token lifetime, and not-before time. Require signed tokens and an expiration. Reject malformed tokens, missing required values, and validation/configuration errors.
- Accept API access tokens only. An OIDC ID token is for a client, not this API; reject it through strict API audience and token-profile validation. Do not weaken audience checks to accommodate ID tokens.
- Permit only an explicit asymmetric signing-algorithm allowlist selected for supported providers (initial recommendation: RS256, PS256, and ES256 where provider interoperability is verified). Reject `none`, symmetric algorithms, and any algorithm not explicitly allowed. Never trust the token's `alg` header as policy.
- Set a small, bounded clock skew (initial recommendation: 60 seconds; hard maximum: 2 minutes). Validate `exp` and `nbf`; do not silently disable lifetime checks.
- Require a non-empty `sub`. Construct a stable application user key from the pair `(validated issuer, subject)`, preserving issuer separation. Do not use email, display name, or a subject alone as a globally unique user key.

### OIDC metadata and signing keys

Use the handler's standard OIDC configuration manager for discovery, metadata caching, signing-key lookup, and refresh on an unknown key identifier, subject to its bounded refresh behavior. Trust only keys obtained from the configured issuer's HTTPS JWKS metadata. A metadata retrieval failure must not cause validation to be skipped or fall back to an untrusted source. A token signed by an unknown/unavailable key fails authentication unless a trusted refreshed configuration supplies that key. Tests must cover cache and refresh behavior using a local simulated metadata/JWKS endpoint.

### Tenant and permission mapping

- Tenant is optional in the generic identity contract. For a resource or policy requiring tenant scope, configuration must name the issuer-specific tenant claim and absence/invalidity must fail closed. Do not assume a universal `tid` claim.
- Define explicit, issuer-scoped mappings from configured claim types and exact allowed claim values to internal permissions such as `agent:respond`. A mapping must name the issuer (and audience/scheme where needed), claim type, accepted value, and resulting application permission.
- Do not automatically equate external `role`, `groups`, `scope`, or `scp` values with internal permissions. No claim contributes permission unless an operator has explicitly mapped it. Unmapped claims grant nothing. Avoid wildcard claim values and broad group expansion.
- Multiple issuers are permitted only through a fixed allowlist. Each issuer has its own exact authority, audience, tenant mapping, and permission mapping. Reject duplicate/conflicting issuer configuration; never perform dynamic discovery based on an untrusted `iss` value. The validated issuer selects only among preconfigured mappings.
- Entra ID, Keycloak, and other compatible OIDC providers use the same internal contracts. Any provider-specific claim normalization belongs in the API adapter/configuration, never in application authorization contracts.

## Security controls and preserved boundaries

- Reject-all remains the default when no trusted provider is configured. Missing, incomplete, contradictory, or invalid configuration fails closed at startup. No local token issuer, fake production scheme, configuration-only Boolean, or development bypass is allowed.
- Development/test handlers are test-only and can never satisfy trusted external-binding readiness.
- Establish `AuthenticatedIdentity` only after the framework reports successful authentication and the claim mapper validates the required subject and configured mappings. Request bodies cannot set user, tenant, issuer, or permissions.
- Authorization stays deny-by-default. Resource owner and tenant are obtained from authoritative lookup before scope evaluation; the current in-memory lookup remains synthetic and is not production storage.
- Require operation/resource authorization before orchestration and again at the application operation boundary before model invocation. No tool or MCP execution is enabled by this decision.
- Log authentication outcomes using bounded failure categories and correlation identifiers only. Never log bearer tokens, token payloads, raw sensitive claims, or exception text that may contain them. Keep detailed validation data out of client responses.
- Keep the core independent of identity-provider SDKs and keep Semantic Kernel, model providers, MCP, and future GenUI independent of authentication implementation details.

## External network-binding readiness

The existing policy must not infer readiness from a configuration assertion, a marker alone, or the presence of arbitrary authentication services. The proposed implementation must compute readiness from the effective runtime registration and validated configuration: the effective default authenticate/challenge scheme must resolve to the standard JWT Bearer handler; its validated options must contain the fixed HTTPS authority/metadata source, expected API audience, issuer/signature/audience/lifetime validation, allowed algorithms and bounded clock skew; and the required authentication, authorization, identity-mapping, and protected-route enforcement must be present. Development/test schemes and reject-all do not qualify.

Readiness must be checked before an externally reachable listener can accept traffic. If the host cannot prove that ordering or any capability/options are unresolved or invalid, it must bind to loopback or fail startup; it must not optimistically open an external listener and validate later. Add an explicit integration/startup test that proves invalid/missing auth configuration cannot expose an external socket and valid trusted configuration can only do so after the complete pipeline is installed. Until those implementation tests pass, external binding remains prohibited. Forwarded headers and reverse-proxy trust remain out of scope.

## Expiry, rotation, revocation, and operations

- Access-token expiry and `nbf` are enforced on every authentication. Recommend short-lived access tokens (initial operational target: 5–10 minutes, subject to issuer capability and deployment review); do not extend acceptance to compensate for long token lifetimes.
- Standard OIDC metadata/JWKS refresh handles normal key rotation. Test old/new keys across overlap and removal, unknown key IDs, refresh throttling, and metadata outages. Do not claim a universal refresh time; document the selected handler/cache behavior when implemented.
- Self-contained JWTs cannot generally be revoked immediately by this API without an additional online revocation/introspection mechanism or local denylist. This design selects no such mechanism. A compromised token may remain usable until expiry; short lifetimes reduce but do not eliminate that window.
- Emergency issuer/key disablement needs an operator-controlled way to disable the issuer/key set and force a fail-closed reload or restart. Do not promise immediate revocation from configuration reload. Define cache invalidation, reload validation, and recovery behavior during implementation; a failed reload must retain the safe state and must not restore a disabled issuer.
- Configuration reload is not presumed safe by default. Any future reload must atomically validate the complete issuer/audience/algorithm/claim mapping and readiness state. Invalid reloads must not partially apply or enable external binding. Until this behavior is tested, require restart for auth configuration changes.
- Authentication diagnostics should distinguish missing credentials, invalid credentials, unavailable metadata, and invalid server configuration without recording raw tokens or claims. Return 401 for absent/invalid authentication, 403 for an authenticated but unauthorized operation, and a safe server failure/startup refusal for configuration or provider availability conditions as designed. Do not disclose validation internals to callers.

## Consequences

- Application authorization contracts remain provider-neutral while HTTP authentication becomes framework-native.
- The raw bearer validator and custom authentication middleware are retired from the production path when Milestone 1C is implemented; the reject-all behavior remains until then.
- Claim mapping, readiness proof, per-issuer configuration, key refresh, safe diagnostics, and operational recovery become explicit implementation and test responsibilities.
- There is no immediate JWT revocation guarantee. Token lifetime and issuer/key emergency procedures must be reviewed before production use.
- No production readiness claim follows from this design or its tests alone.

## Test and implementation acceptance criteria

Use local ephemeral asymmetric signing keys and simulated HTTPS-capable discovery/JWKS endpoints; tests must not call a public identity provider or use real credentials. Cover:

1. Valid signed access token; invalid signature; expired and not-yet-valid token; wrong issuer; wrong audience; malformed token; missing subject; unsupported/unsigned/symmetric algorithm.
2. Missing or invalid required tenant; issuer-specific tenant mapping; unmapped role/group/scope grants no permission; explicit permission mapping succeeds; multiple issuer separation and conflicting configuration rejection.
3. Initial signing-key discovery, normal key rotation, unknown key, old-key removal, metadata failure, refresh/cache behavior, and emergency issuer/key disablement behavior.
4. Missing, malformed, insecure, contradictory, or incomplete configuration fails closed. No issuer or metadata URL is derived from the token.
5. Development/test authentication cannot qualify for external binding. External binding readiness uses the actual standard handler, validated options, and complete route pipeline; startup validation is proven to run before any external listener accepts connections. Reject-all remains loopback-only.
6. HTTP 401 for missing/invalid identity; HTTP 403 for authenticated unauthorized operations; body-supplied identity/tenant/permission has no effect; cross-user and cross-tenant resource access is denied; no model-provider call occurs before authorization; authorized synthetic mock flow still works.
7. Captured logs and error responses contain no bearer token, token payload, sensitive user/tenant claims, or validation exception details.

The implementation must also run the Release build, full API test suite, `git diff --check`, and relevant security integration tests. Update ADR, roadmap, security baseline, and handoff only to reflect verified behavior. Milestone 1C must remain unchecked until the implementation and review criteria pass.

## Deferred decisions requiring review

- Which issuer(s), authority URLs, and API audiences are approved for first deployment?
- Which claim formats and exact values map to `agent:respond` and future permissions?
- Which resource classes require tenant claims, and what issuer-specific claim identifies the tenant?
- Are RS256, PS256, and ES256 the correct initial asymmetric allowlist for chosen providers?
- Is a 60-second clock skew (maximum two minutes) acceptable?
- What access-token lifetime and emergency disablement response time are operationally acceptable given that immediate self-contained JWT revocation is not provided?
- Should external binding be supported in the first implementation, or remain loopback-only until a separate deployment/security review?
- What restart/reload policy and metadata outage behavior are acceptable for the first provider configuration?
