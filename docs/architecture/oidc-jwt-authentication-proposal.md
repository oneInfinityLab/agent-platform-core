# OIDC/JWT Authentication Architecture Proposal — Review Copy
- Status: Proposed (review-copy status retained)
- Date: 2026-12-04
- Authority note: This standalone review copy remains Proposed; the authoritative decision and current approval status are recorded in ADR-0010.
- Review note: The user approved the 13 REV-005 recommendations as architecture requirements on 2026-12-04. REV-008 later formally approved ADR-0010 and authorized bounded Milestone 1C implementation.
- REV-006 note: The user accepted the 5–15-minute access-token target, the long-term multi-provider direction, and provider-neutral identity/authorization contracts; immediate individual-user JWT revocation and multi-provider support in Milestone 1C are deferred, and a future provider-neutral user access/revocation capability remains open. At the time, this review did not formally approve ADR-0010; REV-008 subsequently did.
- REV-007 note: The user accepted the future application-user access-status direction (detailed design remains Open) and the additional OIDC, claim, emergency-key, multi-provider, and loopback requirements. At the time, ADR-0010 remained Proposed; REV-008 subsequently formally approved it and authorized bounded implementation.

## Context

Milestone 1A established provider-neutral identity and authorization contracts. Milestone 1B hardened the boundary: the shipped `RejectAllRequestIdentityValidator` rejects every credential, authorization defaults to deny, resource ownership comes from `IResourceOwnershipLookup`, request bodies cannot establish identity, and the model provider is not called before authorization. The sample binds to loopback. No production identity provider or JWT validation is implemented.

Milestone 1C needs a standards-based authentication adapter without coupling the generic core to Microsoft Entra ID or another provider. It must retain application identity and authorization contracts while avoiding custom JWT parsing, signature validation, metadata retrieval, and key rotation logic. This ADR records the accepted architecture and policy; approval authorizes only the bounded single-issuer Milestone 1C implementation and does not itself change runtime behavior or enable token acceptance.

## Considered options

### A. ASP.NET Core authentication middleware with the standard JWT Bearer handler

Use the framework authentication/authorization pipeline and its standard JWT Bearer handler with OIDC discovery. Configure a fixed issuer and API audience per deployment. Map claims from an authenticated principal into the existing application identity contract at the HTTP boundary.

Advantages include standard validation and metadata/key-refresh behavior, framework-native authentication outcomes, testability with local metadata/JWKS endpoints, and less custom security-sensitive code. Framework identity types remain confined to the API adapter.

### B. Retain `IRequestIdentityValidator` and implement a JWT/OIDC adapter

Keep passing raw bearer strings to a custom adapter that uses standards-based token libraries for validation and OIDC discovery. This requires fewer changes to the existing seam but recreates responsibilities already provided by ASP.NET Core, increases the chance of mishandling metadata and key refresh, and keeps a raw-token interface in the security-critical path.

## Decision

**Approved decision: adopt option A for Milestone 1C implementation.** Use ASP.NET Core standard authentication and authorization middleware with the standard JWT Bearer handler and OIDC discovery. Do not write a JWT parser, signature validator, metadata client, or token issuer.

Replace `RequestAuthenticationMiddleware` and the raw-token `IRequestIdentityValidator` production path with `UseAuthentication` and `UseAuthorization`. Preserve `AuthenticatedIdentity`, `ValidatedIdentityData` (or an equivalent provider-neutral value), `IAuthenticationContextAccessor`, `IApplicationAuthorizer`, and authoritative resource lookup. A narrow API-boundary mapper may establish application identity only from an authenticated principal after validating required claims and explicit mappings. Do not pass `ClaimsPrincipal`, `HttpContext`, JWT types, or provider SDK types into domain/application services.

The default composition remains reject-all. The API remains loopback-only throughout Milestone 1C, even when a trusted issuer is configured. Formal approval adds no authentication scheme, package, or token acceptance by itself. It does not authorize immediate individual-token revocation, multiple-provider runtime support, account linking, tools, MCP, or external binding.

## Authentication contract

### Authentication handler configuration

Explicitly configure and test effective JWT Bearer options: `MapInboundClaims = false`, `SaveToken = false`, `IncludeErrorDetails = false`, `RequireHttpsMetadata = true`, `RefreshOnIssuerKeyNotFound = true`, RS256-only algorithm allowlisting, and exact issuer, audience, signature, lifetime, and not-before validation. Do not rely on security-sensitive defaults.

### Issuer, audience, signature, and token profile

- Milestone 1C supports exactly one explicitly configured issuer and one API audience per deployment. Never select either from token/request input or tenant claims.
- Multi-provider support is an Accepted long-term direction, not Milestone 1C scope. Future providers must be allowlisted with isolated issuer-specific audiences, keys, metadata trust, claim mappings, tenant rules, and permissions. Keep stable identity `(issuer, subject)` and extend the adapter, not application authorization contracts. Separate deployments per provider remain a valid future option.
- Use the fixed configured issuer for HTTPS OIDC discovery and validate the metadata issuer exactly. Never derive a metadata destination from an unvalidated token/request. Do not require `jwks_uri` to share the issuer host universally; explicitly review and constrain any off-origin trust.
- Require exact issuer/audience, valid signature/key, expiration and lifetime checks, and not-before validation. Reject malformed tokens and missing required values. Exact audience semantics include case and trailing-slash behavior of the resolved IdentityModel version; disable trailing-slash equivalence if supported and prove exact matching in tests. Accept API access tokens only, not ID tokens.
- Allow only RS256 initially. Reject `none`, symmetric, and unsupported algorithms independently of token headers. Use exactly 60 seconds of clock skew.
- Retain the 5-to-15-minute issuer access-token issuance target and verify actual lifetimes in integration tests. Do not add custom maximum-token-lifetime validation in Milestone 1C absent a demonstrated security/provider requirement.
- Require a non-empty subject; derive stable identity from validated issuer plus issuer-specific subject, never email/display name.

### OIDC metadata and signing-key rotation

Use standard handler discovery, metadata caching, key lookup, and refresh. Validate the metadata issuer exactly and accept keys only through trust rooted at the configured authority. Any off-origin JWKS endpoint needs explicit review and constraints. Metadata failure never skips validation or falls back to an untrusted source. Verify refresh, caching, last-known-good, rotation, and removal behavior against exact selected framework/library versions; test using simulated local discovery/JWKS endpoints.

### Subject, tenant, and permission mappings

- Configure explicit issuer-specific subject, tenant, and permission mappings. Subject is required. Tenant may be optional generally, but tenant-scoped operations fail closed if required tenant data is absent, malformed, conflicting, or invalid.
- Conflicting duplicate singular identity claims, including subject or tenant, reject identity; never arbitrarily choose a value. Identical singular duplicates may be treated as one only under an explicit mapper rule.
- Permission values are exact and case-sensitive allowlist matches. Duplicate identical values are deduplicated. Malformed/unmapped values grant nothing.
- Never implicitly convert roles, groups, `scope`, or `scp` into permissions. No wildcard or automatic role/group expansion.
- Keep provider-specific normalization at the API adapter; application contracts stay provider-neutral.

## Security controls and preserved boundaries

- When no OIDC configuration block is supplied, reject-all remains the default. If an OIDC configuration block is supplied but incomplete, contradictory, or invalid, fail closed at startup. No local issuer, fake production scheme, configuration-only Boolean, or development bypass is allowed.
- Authentication configuration is immutable after startup for the first implementation. Require an application restart for issuer, audience, algorithm, claim mapping, or related authentication configuration changes. No hot reload is supported.
- Establish `AuthenticatedIdentity` only after successful framework token validation and claim mapping. Request bodies cannot set user, tenant, issuer, or permissions.
- Authorization stays deny-by-default. Resource owner and tenant come from authoritative lookup before scope evaluation; the current in-memory lookup remains synthetic and is not production storage.
- Require operation/resource authorization before orchestration and at the application operation boundary before model invocation.
- Tool execution and MCP execution remain disabled throughout Milestone 1C.
- Never log bearer tokens, token payloads, raw sensitive claims, or exception text that may contain them. Return generic authentication errors and bounded diagnostics.
- Keep Semantic Kernel, model providers, MCP, and future GenUI independent of authentication-provider implementation details.
### Endpoint authorization coverage

- Classify every API endpoint as protected or explicitly anonymous. An unclassified endpoint is a startup/test failure.
- Every protected endpoint must have an effective authorization policy; authentication middleware alone is insufficient.
- Explicitly anonymous endpoints must be enumerated and expose only approved information. The health endpoint may return health status only.
- Resource-scoped application authorization remains mandatory before orchestration and model invocation, regardless of endpoint policy.

### Production and test authentication separation

Test authentication handlers must be available only to test composition and must not be registered or selectable in production composition. Production composition retains reject-all behavior unless a valid trusted authentication configuration is explicitly established. Tests must verify the production service registration and effective schemes, not only handler behavior.

## Network binding

The API remains loopback-only throughout Milestone 1C regardless of authentication registration or readiness. Reject external URLs, port-only external bindings, non-loopback Kestrel endpoints, and every other supported external listener configuration at startup. Forwarded-header and reverse-proxy support remains out of scope; forwarded headers cannot establish trust or permit external binding.

Gate A implementation removed the trusted-authentication registration exception. Unsafe URL/configuration paths and programmatic external listeners fail closed regardless of authentication registration; the endpoint guard also rejects callback replacement. Focused network integration tests pass. This is a verified partial implementation result, not a production-readiness claim.

## Expiry, rotation, revocation, and operations

- Enforce expiration and not-before. Retain the 5-to-15-minute token target and verify actual issued lifetimes; no custom maximum-lifetime validation in Milestone 1C absent a demonstrated requirement.
- Test normal metadata/JWKS rotation, key overlap/removal, unknown keys, refresh and outage behavior against selected library versions.
- Offline self-contained JWT validation does not provide immediate revocation. An already-issued JWT may remain usable until expiry while its key remains trusted; 60-second skew may extend nominal expiry. Short-lived tokens reduce exposure but do not provide immediate revocation.
- Distinguish IdP account status, IdP refresh-session/token revocation, application-level user access status, and revocation of an already-issued access JWT. Disabling an IdP account can block future issuance and may revoke sessions, depending on provider, but does not guarantee existing JWT invalidation.
- Immediate individual-JWT revocation, denylisting, introspection, and per-request status checks are outside Milestone 1C. A provider-neutral application-user access-status capability is an Accepted future direction; detailed design remains Open. Key it by validated `(issuer, subject)`. Business status is `Enabled`, `Disabled`, or `Unknown`; service unavailability is a separate outcome. Operations requiring verification fail closed if status cannot be established. Define freshness, maximum staleness, cache invalidation, fleet propagation, audit, recovery, privacy, and outage behavior before implementation. Keep IdP revocation separate from application access disablement.
- For emergency issuer-wide compromise, disable issuer trust and keep service stopped/isolated until trust is independently re-established.
- For one compromised key while issuer remains trusted: identify issuer/key through trusted incident channel; remove affected instances from traffic; keep them stopped/isolated while unverified; disable/rotate key through provider incident procedure; refresh trusted metadata; inspect effective keys on every active instance; verify each rejects a synthetic old-key token and accepts a synthetic approved replacement-key token; record coverage, version, time, and approval without secrets; resume only after all serving instances pass. Restart alone is never proof. One-key removal is insufficient when issuer-wide trust is compromised.
- Emergency response SLA remains Open pending provider propagation, cache, fleet, availability, and risk evidence; do not invent a numeric target.
- Return generic 401/403 outcomes and do not log credentials, claims, or validation internals.

## Consequences

- Application authorization remains provider-neutral while HTTP authentication is framework-native.
- The custom raw-token validator/middleware leave the production path only when Milestone 1C is implemented; reject-all remains until then.
- Milestone 1C is limited to one issuer/audience, RS256, exact validation, 60-second skew, immutable startup configuration, explicit claim mappings, and loopback-only binding regardless of authentication registration. Multi-provider support is an Accepted future direction but Deferred beyond Milestone 1C.
- Immediate revocation of an already-issued individual JWT is Deferred; short-lived tokens do not provide immediate revocation. Future provider-neutral application-user access status is an Accepted direction with detailed design Open. No denylist, introspection, or per-request status lookup is included in Milestone 1C.
- Identical duplicate permission values deduplicate; conflicting duplicate singular identity claims reject identity. No custom maximum-token-lifetime validation is included absent a demonstrated requirement.
- Emergency key removal requires per-instance proof of old-key rejection and replacement-key acceptance. Issuer-wide compromise keeps issuer disabled until independently re-established. Restart alone is not proof; response SLA remains Open.
- Future providers use allowlisting and issuer-qualified identity. Equal subjects, emails, or usernames never automatically link accounts. Separate deployment per provider remains a valid future option.
- No production readiness claim follows from this design or tests.

## Test and implementation acceptance criteria

Use local ephemeral RS256 keys and simulated OIDC discovery/JWKS endpoints; never use public providers or real credentials. Cover:

1. Valid/invalid signature; expired/not-yet-valid; wrong issuer/audience; malformed token; missing subject; unsupported, unsigned, and symmetric algorithms.
2. Explicit subject/tenant/permission maps; missing required tenant; unmapped roles/groups/scopes grant nothing; allowlisted permission succeeds.
3. Discovery, rotation, unknown and removed keys, metadata failure, cache/refresh, and emergency procedures.
4. Missing, malformed, contradictory, or invalid config fails closed; changes require restart.
5. Production remains reject-all absent valid trusted configuration; test schemes cannot replace production. External binding fails on every path, even with valid JWT registration.
6. HTTP 401/403; request-body identity spoofing has no effect; cross-user/tenant denied; no model call before authorization.
7. Logs/responses contain no tokens, sensitive claims, or validation details; tools/MCP unavailable.
8. Effective handler options assert inbound mapping off, token saving off, error details off, HTTPS metadata, RS256 allowlist, and exact issuer/audience/signature/lifetime/nbf validation.
9. Every endpoint classified protected or anonymous, with effective policies and approved health output.
10. Permissions are exact/case-sensitive; identical duplicates dedupe; malformed values, wildcards, implicit role expansion, or automatic scope/role/group conversion grant nothing.
11. Conflicting duplicate subject/tenant claims reject identity; required tenant missing/malformed/conflicting/invalid denies tenant-scoped operations.
12. Metadata tests verify exact issuer, HTTPS, reviewed off-origin JWKS policy, no token-controlled discovery, and no untrusted fallback.
13. Per-instance emergency exercise proves rejection with compromised key and acceptance with approved replacement; issuer-wide compromise keeps issuer disabled. Restart alone is insufficient.
14. Integration tests verify actual lifetimes against the 5-to-15-minute issuance target. Do not add custom max-lifetime rejection absent demonstrated need.
15. If later implemented, access-status tests distinguish `Enabled`, `Disabled`, `Unknown`, and unavailable service, fail closed for required operations, and cover freshness/propagation/audit/recovery/privacy.
16. If later implemented, multi-provider tests verify fixed allowlist, per-issuer isolation, `(issuer, subject)`, no auto-linking, and no arbitrary discovery; not Milestone 1C scope.

Run Release build, full API tests, `git diff --check`, and security integration tests for implementation. ADR-0010 is Accepted; Milestone 1C remains incomplete until criteria pass.

## Remaining decisions

REV-005's 13 recommendations remain Accepted as architecture requirements. REV-006's accepted/deferred/open dispositions remain historically recorded. REV-007 accepts the future application-user access-status direction (detailed design Open), distinction of IdP and application states, duplicate-claim rules, per-instance emergency key verification, multi-provider constraints, and loopback enforcement. The user formally approved ADR-0010 on 2026-12-04, authorizing only the bounded single-issuer Milestone 1C implementation. Deployment issuer URL, audience, claim names/formats, provider token lifetime behavior, future access-status freshness/failure contract, metadata/cache behavior, and emergency SLA remain Open. No custom maximum-lifetime validation is added absent a demonstrated requirement. Multi-provider runtime support and immediate revocation remain deferred.

## Implementation status note (2026-12-04)

This review copy remains **Proposed** and is not the authoritative decision record; ADR-0010 remains authoritative and Accepted. The earlier Gate B status in this review copy is a historical snapshot and is superseded by REV-010 and the current handoff.

The bounded implementation now uses standard ASP.NET Core JwtBearer/OIDC discovery for one configured HTTPS issuer and audience, with an explicit `RejectAll` scheme when no OIDC block is supplied. Gate B is resolved by a post-validation integrity check over the original validated token payload; standard IdentityModel continues to perform all cryptographic and issuer/audience/lifetime validation. The API rejects conflicting duplicate subject/tenant claims before constructing application identity. Local HTTPS discovery/JWKS integration tests cover configuration, permissions, metadata, key rotation/removal, resource authorization, endpoint classification, and log redaction.

No production issuer, audience, or claim map is configured in this repository. Loopback-only binding remains mandatory regardless of authentication. A known removed key may remain accepted while an instance retains cached metadata; operations must prove old-key rejection and replacement-key acceptance on every active instance. Persistent ownership storage, reverse-proxy support, immediate individual-token revocation, multi-provider runtime, tool execution, and MCP execution remain unavailable or deferred. No production-readiness claim is made.

## Pre-implementation gate snapshot (2026-12-04; historical)

Loopback enforcement (Gate A) is implemented and its focused integration tests pass. The selected `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 package resolves IdentityModel 8.19.2. Gate B is blocked: both standard IdentityModel token handlers collapse repeated raw JSON singular claim names to the last value. The authenticated principal therefore cannot distinguish conflicting duplicate subject or tenant claims. No acceptable standard-handler-compatible fail-closed approach is established, and custom JWT parsing is prohibited. Production authentication code has not been implemented; resolve this blocker before continuing.
