# ADR-0010: Replaceable OIDC/JWT authentication architecture
- Status: Proposed
- Date: 2026-12-04

## Context

Milestone 1A established provider-neutral identity and authorization contracts. Milestone 1B hardened the boundary: the shipped `RejectAllRequestIdentityValidator` rejects every credential, authorization defaults to deny, resource ownership comes from `IResourceOwnershipLookup`, request bodies cannot establish identity, and the model provider is not called before authorization. The sample binds to loopback. No production identity provider or JWT validation is implemented.

Milestone 1C needs a standards-based authentication adapter without coupling the generic core to Microsoft Entra ID or another provider. It must retain application identity and authorization contracts while avoiding custom JWT parsing, signature validation, metadata retrieval, and key rotation logic. This ADR proposes architecture and policy only; it does not change runtime behavior or enable token acceptance.

## Considered options

### A. ASP.NET Core authentication middleware with the standard JWT Bearer handler

Use the framework authentication/authorization pipeline and its standard JWT Bearer handler with OIDC discovery. Configure a fixed issuer and API audience per deployment. Map claims from an authenticated principal into the existing application identity contract at the HTTP boundary.

Advantages include standard validation and metadata/key-refresh behavior, framework-native authentication outcomes, testability with local metadata/JWKS endpoints, and less custom security-sensitive code. Framework identity types remain confined to the API adapter.

### B. Retain `IRequestIdentityValidator` and implement a JWT/OIDC adapter

Keep passing raw bearer strings to a custom adapter that uses standards-based token libraries for validation and OIDC discovery. This requires fewer changes to the existing seam but recreates responsibilities already provided by ASP.NET Core, increases the chance of mishandling metadata and key refresh, and keeps a raw-token interface in the security-critical path.

## Decision

**Recommend option A for Milestone 1C implementation.** Use ASP.NET Core standard authentication and authorization middleware with the standard JWT Bearer handler and OIDC discovery. Do not write a JWT parser, signature validator, metadata client, or token issuer.

Replace `RequestAuthenticationMiddleware` and the raw-token `IRequestIdentityValidator` production path with `UseAuthentication` and `UseAuthorization`. Preserve `AuthenticatedIdentity`, `ValidatedIdentityData` (or an equivalent provider-neutral value), `IAuthenticationContextAccessor`, `IApplicationAuthorizer`, and authoritative resource lookup. A narrow API-boundary mapper may establish application identity only from an authenticated principal after validating required claims and explicit mappings. Do not pass `ClaimsPrincipal`, `HttpContext`, JWT types, or provider SDK types into domain/application services.

The default composition remains reject-all. The API remains loopback-only throughout Milestone 1C, even when a trusted issuer is configured. This ADR adds no authentication scheme, package, or runtime token acceptance.

## Authentication contract

### Issuer, audience, signature, and token profile

- Initially support exactly one explicitly configured issuer and one API audience per deployment. Do not select either value from a token, request, or tenant claim. Multi-issuer deployments require a future ADR.
- Retrieve OIDC discovery metadata and JWKS only from the configured issuer over HTTPS. Do not permit arbitrary metadata URLs or issuer wildcards.
- Require exact issuer and audience validation, a valid signature and signing key, lifetime validation, and not-before validation. Require signed tokens and an expiration; reject malformed tokens and missing required values.
- Accept API access tokens only. Do not weaken the API audience check to accept an OIDC ID token.
- Allow RS256 initially. Reject `none`, symmetric algorithms, and all algorithms other than RS256. Never take algorithm policy from the token header.
- Use exactly 60 seconds of clock skew. Validate `exp` and `nbf`; do not disable lifetime checks.
- Require a non-empty subject claim. Construct the stable application user key from the validated issuer and issuer-specific subject value, not email or display name.

### OIDC metadata and signing-key rotation

Use the standard handler's OIDC configuration support for discovery, metadata caching, signing-key lookup, and refresh. Trust only keys obtained from the configured issuer's HTTPS JWKS metadata. Metadata failure must never skip validation or cause fallback to an untrusted source. Unknown-key tokens fail authentication unless refreshed trusted metadata supplies the key. Test discovery and rotation against local simulated metadata/JWKS endpoints.

### Subject, tenant, and permission mappings

- Configure explicit issuer-specific mappings for the subject, tenant, and permission claim types. The subject mapping is required. Tenant may be optional for the generic identity contract, but any resource/policy requiring tenant scope must configure its tenant claim and fail closed when that claim is absent or invalid. Do not assume `tid` or any other provider-specific claim is universal.
- Use an explicit allowlist mapping from configured permission claim type and exact accepted claim values to internal permissions such as `agent:respond`. Unmapped values grant nothing.
- Never automatically convert arbitrary external roles or groups into application permissions. Do not implicitly treat `scope`, `scp`, roles, groups, or other claim values as application permissions; any such source requires an explicit issuer-specific allowlist mapping.
- Keep Entra ID, Keycloak, and other compatible OIDC providers behind the same application contracts. Provider-specific claim normalization stays in API configuration/adapter code.

## Security controls and preserved boundaries

- Reject-all remains the default when no trusted provider is configured. Missing, incomplete, contradictory, or invalid configuration fails closed at startup. No local issuer, fake production scheme, configuration-only Boolean, or development bypass is allowed.
- Authentication configuration is immutable after startup for the first implementation. Require an application restart for issuer, audience, algorithm, claim mapping, or related authentication configuration changes. No hot reload is supported.
- Establish `AuthenticatedIdentity` only after successful framework token validation and claim mapping. Request bodies cannot set user, tenant, issuer, or permissions.
- Authorization stays deny-by-default. Resource owner and tenant come from authoritative lookup before scope evaluation; the current in-memory lookup remains synthetic and is not production storage.
- Require operation/resource authorization before orchestration and at the application operation boundary before model invocation.
- Tool execution and MCP execution remain disabled throughout Milestone 1C.
- Never log bearer tokens, token payloads, raw sensitive claims, or exception text that may contain them. Return generic authentication errors and bounded diagnostics.
- Keep Semantic Kernel, model providers, MCP, and future GenUI independent of authentication-provider implementation details.

## Network binding

The API must remain loopback-only throughout Milestone 1C. A configured and functioning JWT Bearer/OIDC provider does not qualify for external binding during this milestone. Reject external URLs, port-only external bindings, and non-loopback Kestrel endpoints at startup regardless of authentication configuration. No listener may open externally, and forwarded-header/reverse-proxy support remains out of scope. Any future proposal to allow external binding requires a separate reviewed decision and deployment/security tests.

## Expiry, rotation, revocation, and operations

- Enforce expiry and not-before on every authentication. Target short-lived access tokens of 5–15 minutes, preferably at the shorter end when supported by the issuer.
- Use standard OIDC metadata/JWKS refresh for normal signing-key rotation. Test key overlap, new-key discovery, old-key removal, unknown key identifiers, refresh behavior, and metadata outages.
- Self-contained JWTs do not provide immediate revocation at this API. A compromised token may be accepted until expiry while its signing key remains trusted; short lifetimes reduce but do not eliminate that window. No immediate per-token revocation guarantee is made.
- Emergency issuer disablement: stop the API or keep it isolated on loopback, remove/disable the issuer configuration so startup retains reject-all/fails closed, then restart. Restore service only after an approved configuration is verified.
- Emergency signing-key disablement: coordinate urgent removal/rotation of the compromised key at the trusted issuer, keep the API stopped or isolated on loopback, and restart the API to discard in-process metadata/JWKS cache. A token signed by a key still present in trusted metadata may remain valid until expiry; no instant key/token revocation is promised. The implementation must document the issuer-specific key-removal and cache-refresh procedure.
- Authentication diagnostics distinguish missing credentials, invalid credentials, metadata availability, and invalid server configuration without logging tokens or sensitive claims. Return 401 for missing/invalid authentication and 403 for authenticated but unauthorized operations; do not expose validation internals.

## Consequences

- Application authorization contracts remain provider-neutral while HTTP authentication becomes framework-native.
- The custom raw-token validator and request middleware are retired from the production path when Milestone 1C is implemented; reject-all remains until then.
- The initial implementation supports one issuer/audience pair per deployment, RS256 only, exact issuer/audience validation, 60-second clock skew, immutable startup configuration, and loopback-only binding.
- There is no immediate self-contained JWT revocation guarantee. Operational token lifetime and emergency disablement procedures must be reviewed before production use.
- No production readiness claim follows from this design or its tests.

## Test and implementation acceptance criteria

Use local ephemeral RS256 signing keys and simulated OIDC discovery/JWKS endpoints. Tests must not call a public identity provider or use real credentials. Cover:

1. Valid signed access token; invalid signature; expired and not-yet-valid token; wrong issuer; wrong audience; malformed token; missing subject; unsupported, unsigned, and symmetric algorithms.
2. Issuer-specific subject, tenant, and permission claim mappings; missing tenant when required; unmapped role/group/scope grants no permission; explicit permission allowlisting succeeds.
3. Initial signing-key discovery, normal key rotation, unknown key, old-key removal, metadata failure, cache/refresh behavior, and documented emergency issuer/key disablement procedure.
4. Missing, malformed, contradictory, or invalid issuer/audience/claim/algorithm configuration fails closed. Configuration is immutable after startup; changes require restart.
5. Development/test authentication cannot replace the reject-all production default. External binding is rejected for all Milestone 1C configurations, including when the standard JWT Bearer handler is valid and configured. Loopback behavior is verified over actual host configuration paths.
6. HTTP 401 for missing/invalid identity; HTTP 403 for authenticated but unauthorized operations; body-supplied identity/tenant/permission has no effect; cross-user/tenant resource access is denied; the model provider is not called before authorization.
7. Captured logs and error responses contain no bearer token, token payload, sensitive identity claims, or validation exception details. Tool and MCP execution remain unavailable.

The implementation must also run the Release build, full API tests, `git diff --check`, and relevant security integration tests. Milestone 1C remains incomplete until these criteria pass and the ADR is approved.

## Remaining decisions

The policy choices in this ADR are settled for the proposal. Deployment-specific issuer URL, API audience value, exact claim names/value formats, and issuer-side emergency key-removal SLA still need to be supplied and reviewed before implementation/deployment. The ADR remains Proposed pending architectural approval.
