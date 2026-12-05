# REV-007 — OIDC/JWT Remaining Architecture Decisions

**Date:** 2026-12-04
**Disposition:** The user accepted the recommendations in this review, subject to the refinements recorded here. This is architecture direction, not formal approval of ADR-0010 and not authorization to implement Milestone 1C.
**Authority:** ADR-0010 remains Proposed and is the decision record. This review, the review log, and the proposal synchronize the accepted direction while preserving deferred implementation and open detailed design.

## 1. Individual-user revocation

### Distinct states and events

1. **IdP account status:** whether an account can authenticate or receive future tokens. Disabling it may also invalidate sessions, depending on provider behavior.
2. **IdP refresh-session/token revocation:** whether the provider will issue or refresh future credentials. This does not guarantee invalidation of an access JWT already delivered to a client.
3. **Application-level user access status:** whether this application permits a user to perform its operations, independently of IdP state.
4. **Already-issued access-JWT revocation:** whether the API rejects a self-contained token before normal expiration.

Retain the accepted 5-to-15-minute access-token issuance target and 60-second clock skew. An offline self-contained JWT may remain usable until expiry while its key is trusted; clock skew may extend nominal expiry. **Short-lived tokens reduce exposure but do not provide immediate revocation.**

Immediate individual JWT revocation, token denylists, introspection, and per-request user-status checks remain outside Milestone 1C. A provider-neutral application-user access-status/revocation capability is **Accepted as a future direction; detailed design remains Open**. Key it by validated `(issuer, subject)`. Business status values are `Enabled`, `Disabled`, and `Unknown`; service unavailability is a separate outcome. Operations requiring verification fail closed if status cannot be established. Before implementation define operation coverage, freshness, maximum staleness, cache invalidation, fleet propagation, audit, recovery, privacy, and outage behavior. Keep IdP session/token revocation separate from application access disablement.

**Tradeoff:** offline validation avoids a per-request provider dependency but leaves residual access until expiry. Online introspection or shared state may shorten that window but adds availability, latency, consistency, privacy, and operational costs. No mechanism or numeric freshness SLA is selected.

## 2. Deployment-specific OIDC configuration

### Accepted Milestone 1C requirements

- Use standard ASP.NET Core JWT Bearer authentication and OIDC discovery; do not write custom JWT parsing, signature validation, or discovery.
- Configure exactly one issuer and one audience per deployment. Validate both exactly. Deployment values and claim names remain unresolved; do not invent them.
- Require HTTPS metadata, RS256-only explicit allowlisting, signature/expiration/not-before/lifetime validation, and exactly 60 seconds clock skew.
- Explicitly set and test `MapInboundClaims = false`, `SaveToken = false`, `IncludeErrorDetails = false`, and `RequireHttpsMetadata = true`.
- Use a fixed configured discovery authority and exact metadata-issuer validation. Token/request input never constructs a metadata destination or triggers discovery.
- Do not universally require `jwks_uri` to share the issuer host. Explicitly review and constrain off-origin trust.
- Retain reject-all default, fail-closed startup, and immutable post-startup authentication configuration; changes require restart.
- Configure issuer-specific subject, tenant, and permission mappings. Stable identity is validated `(issuer, subject)`; tenant-scoped operations fail closed if required tenant data is absent or invalid.
- Permission grants require an exact, case-sensitive explicit allowlist. Never implicitly convert roles, groups, `scope`, or `scp` into permissions.
- Identical duplicate permission values are deduplicated; malformed permission claims grant nothing. Conflicting duplicate singular identity claims, including subject or tenant, reject identity; never select one arbitrarily.
- Retain the 5-to-15-minute issuer lifetime target and verify actual token lifetimes in integration tests. Do not add custom maximum-lifetime validation in Milestone 1C absent a demonstrated security/provider requirement.
- A signature-validation-only API does not need an OAuth client secret merely to validate public signing keys. Introspection/provider-management credentials require separate design.

### Tradeoffs and verification

Fixed issuer/audience and explicit mappings constrain trust and prevent request-controlled discovery or implicit privilege mapping. Verify provider-specific discovery/JWKS topology, claim formats, token issuance, and exact framework/library refresh/cache/last-known-good behavior during implementation. No external searches were performed for this review; these checks remain outstanding.

## 3. Emergency signing-key removal

For a compromised signing key while the issuer remains trusted, the accepted operational sequence is:

1. Identify the affected issuer and compromised key through a trusted incident channel.
2. Remove affected API instances from serving traffic.
3. Keep instances stopped or isolated from external traffic while trust removal is unverified.
4. Perform issuer-side key disablement or rotation using the provider's supported incident procedure.
5. Refresh trusted metadata/JWKS through a supported mechanism.
6. Inspect the effective validation key set on every active API instance.
7. Verify every instance rejects a synthetic token signed by the compromised key.
8. Verify every instance accepts a valid synthetic token signed by the approved replacement key.
9. Record instance coverage, configuration/version, verification time, and incident approval without logging tokens or sensitive claims.
10. Resume traffic only after every serving instance passes.

**Restart alone is never proof of key removal.** For issuer-wide trust compromise, removing one key is insufficient: keep issuer trust disabled until independently re-established. Emergency response SLA remains **Open**; do not invent a numeric target without provider propagation, caching, fleet, availability, and risk evidence.

## 4. Future multi-provider identity support

Multiple identity providers are an **Accepted long-term direction**, while implementation in Milestone 1C is **Deferred**; Milestone 1C remains one issuer and one audience per deployment.

Future support should use standard handlers for explicitly allowlisted issuers, isolating each issuer's audience, signing keys, metadata trust, claim mappings, tenant rules, and permissions. Separate deployment per provider remains a valid future option. An unvalidated `iss` may select only an existing fixed allowlist entry; it must never construct a metadata URL or trigger arbitrary discovery.

Use `(issuer, subject)` as stable identity; identical subjects across issuers are different by default. Matching emails, usernames, or subject values never trigger automatic cross-provider account linking. Any later linking requires separate proof-of-control, authorization, audit, and recovery design. Provider expansion extends the authentication adapter without redesigning application authorization contracts.

## Loopback-only implementation requirement

Loopback-only binding is mandatory throughout Milestone 1C regardless of authentication registration. Forwarded headers/reverse proxies remain out of scope. **Implementation gap:** current `ApiNetworkBindingPolicy` can return early when trusted-auth markers are registered, and an existing test expects external binding in that case. This conflicts with the accepted requirement and must be resolved before Milestone 1C is complete. Tests must cover URLs/ports, Kestrel endpoints, trusted-auth registration, and every supported listener path. No code/tests are changed in this review.

## Accepted dispositions

| Item | Disposition |
|---|---|
| 5-to-15-minute access-token target | Accepted |
| Immediate individual JWT revocation in Milestone 1C | Deferred |
| Future provider-neutral application-user access-status capability | Accepted as future direction; detailed design Open |
| Separation of IdP account status and application access status | Accepted |
| Single issuer and audience in Milestone 1C | Accepted |
| Exact issuer/audience and explicit claim validation | Accepted |
| Duplicate and conflicting claim semantics | Accepted |
| No unnecessary custom maximum-lifetime validation | Accepted |
| Emergency key-removal per-instance verification | Accepted |
| Emergency key-removal SLA | Open |
| Multiple identity providers as future direction | Accepted |
| Multi-provider implementation in Milestone 1C | Deferred |
| No automatic cross-provider account linking | Accepted |
| Separate deployment per provider remains valid | Accepted as future option |
| Loopback-only regardless of authentication registration | Accepted; mandatory implementation requirement |

## Suggested acceptance criteria for later implementation

These do not authorize implementation:

- Verify actual access-token lifetimes against the 5-to-15-minute target; do not add custom max-lifetime rejection without demonstrated need.
- Test permission duplicate deduplication, conflicting subject/tenant rejection, and malformed permission denial.
- If future access status is implemented, test `Enabled`, `Disabled`, `Unknown`, and separately unavailable service; required operations fail closed. Bound freshness, maximum staleness, invalidation, fleet propagation, audit, recovery, and privacy.
- Emergency exercises prove every instance rejects old-key tokens and accepts approved replacement tokens; issuer-wide compromise keeps issuer disabled; restart alone cannot pass.
- Future multi-provider tests prove fixed allowlisting, per-issuer isolation, issuer-plus-subject identity, no automatic linking, and no token-controlled discovery.
- Loopback tests cover all supported binding paths with trusted authentication registered; forwarded headers never permit external binding.

## Remaining open details

Deployment issuer, audience and claim values; actual provider token lifetimes; exact framework/library metadata behavior; future access-status freshness/outage design; emergency SLA; and any account-linking requirement remain Open. No production OIDC/JWT or revocation implementation exists. ADR-0010 remains Proposed.