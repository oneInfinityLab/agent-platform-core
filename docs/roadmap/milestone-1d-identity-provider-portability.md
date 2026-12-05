# Milestone 1D — Identity Provider Portability and Microsoft Entra ID Readiness

**Status:** Proposed plan; no Entra implementation is authorized by this document.
**Baseline:** Milestone 1C release `v0.1.0`, commit `df108e2eb484fd7197072d031a94e132e972b68d` (recheck before implementation).
**Review date:** 2026-12-05.

## Objective and scope

Prepare the provider-neutral authentication adapter and operational model for a separately reviewed Microsoft Entra ID integration without coupling the generic core to Entra. Milestone 1D should preserve the current OIDC/JWT security profile and support adding a provider through a narrow authentication adapter that emits the existing application identity and permission contracts.

This plan does not authorize Entra implementation or runtime provider support. Its first increment is limited to synthetic tests of existing provider-neutral contracts and does not change runtime behavior. No Entra packages, tenant identifiers, credentials, registration, or runtime configuration are added. Any change to ADR-0010 policy, production network binding, JWT validation, or authentication dependencies requires a separate design review.

## Current architecture and constraints

- ASP.NET Core standard JwtBearer authentication uses HTTPS OIDC discovery and signing metadata. Its current immutable startup settings represent one exact issuer and one audience per deployment.
- Validation uses exact issuer/audience, signed tokens, signature/lifetime validation, RS256 only, required `exp`, optional validated `nbf`, and 60 seconds of clock skew. Signing metadata refresh is enabled; key-removal timing remains an operational concern.
- `OidcPrincipalMapper` maps only an authenticated principal to the provider-neutral identity data. The current Keycloak profile explicitly maps `sub`, `tenant_id`, and `app_permissions`; the configured permission map is explicit and allowlisted. Unlisted claims grant nothing. The resulting identity key is issuer-qualified subject. Roles, groups, and scopes are not expanded implicitly.
- `RejectAll` remains the no-configuration default; partial/invalid OIDC configuration fails closed. Configuration is immutable after startup.
- API binding remains loopback-only. Tool and MCP execution are disabled. Ownership is synthetic/in-memory; reverse-proxy support, account linking, immediate JWT revocation, and per-request user-status lookups are not implemented.
- Preserve the provider-neutral application authorization contracts. Keep provider/framework claim types in the adapter and do not introduce Microsoft identity packages as a core requirement.

## Milestone 1C Keycloak verification

Previously user-confirmed browser screenshots show:

| Account | `/api/user` | `/api/admin` | Permitted mock-agent request |
|---|---:|---:|---|
| `local-user` | 200 | 403 (expected) | succeeded |
| `local-admin` | 200 | 200 | succeeded |

Both showed successful login and API connectivity. Automated frontend logout tests cover application-local session clearing, no protected fetch without a session, signed-out state after remount, and initiating a new sign-in; API tests cover missing authentication. **Live browser verification of the Keycloak provider session ending, a protected action after logout, and fresh re-login for both accounts remains pending.** Browser automation could not be initialized in this session (node_repl failed to create kernel assets), and no live browser evidence was available. Follow the exact manual procedure in [the validation checklist](../local-keycloak-validation-checklist.md).

The API is stateless: application logout does not revoke a separately retained, already-issued self-contained JWT. Such a token may remain valid until expiration. The accepted 5–15-minute token lifetime target reduces exposure but does **not** provide immediate revocation.

Latest recorded automated results: API suite 129 passed/0 failed/0 skipped; API Release build 0 warnings/errors; frontend suite 17 passed and production build succeeded; Keycloak provisioning Pester suite 12 passed/0 failed. See [Codex handoff](../development/codex-handoff.md) and [validation checklist](../local-keycloak-validation-checklist.md) for provenance and limits. These were not live provider logout tests.

## Entra ID compatibility assessment

The findings below summarize current Microsoft Learn documentation for Microsoft Entra ID's Microsoft identity platform. They establish protocol/provider behavior, not that this repository has been tested against an Entra tenant. Token version, tenant policy, API registration, Conditional Access, and emitted claims must be verified with the future deployment before relying on any mapping.

### Discovery, signing keys, and algorithm

Entra publishes OpenID Connect discovery metadata and JWKS endpoints. Its signing keys rotate periodically and can rotate immediately in an emergency; Microsoft recommends using standard libraries that refresh discovery/key metadata. The current API uses the standard handler, refresh-on-unknown-key, a 12-hour automatic refresh interval, and a 5-minute refresh interval. This is compatible in principle with discovery-based rotation, but the current application’s per-instance cache and emergency key-removal behavior still require a measured operational exercise. A provider-initiated emergency rollover is not proof that each application instance has stopped trusting a removed key.

Microsoft documents asymmetric JWT signatures including RS256 and shows `alg`/`kid` selection. RS256-only is therefore a plausible Entra profile, subject to confirming the actual access-token version and key metadata during integration. Keep the RS256 allowlist and fail closed on any other algorithm.

### Issuer, audience, and token lifetime

Entra v2 OIDC metadata is available beneath a tenant-specific authority; its `iss`, `aud`, and signing-key issuer still need exact validation. Choose a tenant-specific authority and the API's own audience, not an ID token or a token for Microsoft Graph. Decide the API access-token version/resource identifier before setting the exact issuer/audience configuration. v1 and v2 token issuers/audience formats differ, so do not copy an example value into runtime settings.

For a single-tenant deployment, configure one tenant-specific issuer and validate exact `iss` and `aud`. Entra's tenant-independent `/common` and `/organizations` metadata return an issuer template, not one fixed issuer. Multi-tenant validation must additionally bind `tid` to the concrete issuer and to the signing-key issuer; a broad authority alone is not a trust allowlist.

Microsoft documents RS256 signing and standard expiration/not-before claims. The actual issue-time token lifetime remains deployment-dependent: current Microsoft documentation describes a default access-token lifetime that is normally randomized between 60 and 90 minutes, and policies have a 10-minute minimum where supported. Continuous Access Evaluation (CAE)-capable flows may receive much longer (up to 24–28-hour) tokens with event-based revocation behavior. Thus the accepted 5–15-minute target is not guaranteed by Entra defaults: five minutes is below the documented policy minimum, and 10–15 minutes requires validation of tenant policy and token flow. The API currently checks expiry but does not impose a maximum `exp - iat` duration. Decide whether the selected Entra profile can meet the accepted target and what explicit exception review is required if it cannot; do not add max-lifetime validation without an ADR-approved profile and verified provider support.

### Tenant and subject identity

Entra access tokens commonly expose `tid`, `sub`, and `oid`, depending on token version, resource registration, and requested claims. Microsoft documents `sub` as immutable but pairwise to an application ID; `oid` is a tenant-scoped immutable directory object identifier and `tid` identifies the tenant. Provider docs recommend considering `tid` with `oid` for tenant-bound records. The current core contract is issuer plus subject, with tenant kept separately for authorization/resource scoping.

**Proposed mapping for review:** keep `(validated iss, sub)` as the provider-neutral principal key to preserve the accepted ADR-0010 contract; map `tid` into the tenant field and verify the tenant/issuer relationship. Treat `oid` only as an optional provider-side correlation aid if a later decision needs cross-client account association; do not replace `sub`, silently link accounts, or use email/UPN as a key. Because Entra `sub` is pairwise, cross-client identity continuity must be a deliberate design decision.

### Application permissions, app roles, and delegated scopes

Microsoft Entra distinguishes delegated permissions represented by `scp` and application permissions represented by `roles`; app roles can also appear in delegated user tokens. These claims do not have the same semantics as Keycloak's custom `app_permissions` claim. For this React user-login flow, client-credentials-only application permissions do not represent the signed-in user's authorization.

**Required decision:** choose which explicitly declared API permission construct represents each application permission for the interactive user flow. A reviewed mapping could accept exact API-defined app-role values from `roles`, or exact delegated scope values from `scp`; it must not infer `agent:*` permissions from arbitrary tenant roles, built-in directory roles, groups, `wids`, or similarly named claims. `scp` is a space-separated string, so any scope mapping requires strict parsing, exact-value allowlisting, duplicate/malformed-value rules, and tests. If `roles` is selected, accept only exact values declared for this API and explicitly mapped in deployment configuration. Missing/unmapped claims deny access. Do not assume a claim is present until a tenant test proves it.

### Single-tenant and future multi-tenant operation

The first Entra deployment should be single tenant with one exact tenant-specific issuer and one exact API audience, consistent with the current settings model. Any future multi-tenant mode must use an explicit tenant/issuer allowlist and issuer-specific audience, key-issuer validation, claim mapping, tenant policy, and permission mapping. If tenant-independent discovery is used, validate the `tid` format, exact issuer expansion, and the signing key's issuer against `tid`; do not accept `common`, `organizations`, or arbitrary tenant issuers as if they were issuers themselves. Keep the resulting identity semantics stable and provider-neutral.

### Logout and session behavior

The React app uses Authorization Code + PKCE and `oidc-client-ts` RP-initiated sign-out. OIDC discovery exposes a provider end-session endpoint; Microsoft documents a logout endpoint and front-channel logout behavior. That makes protocol support plausible but does not establish the observed browser/session result for this app. Verify app-local state clearing, redirect URI registration, provider-session termination, SSO behavior in a fresh sign-in, and logout behavior in the deployed Entra tenant. Provider logout does not by itself prove that every already-issued bearer token is revoked. CAE, if considered later, is a separate resource/API capability and is not implemented here.

### Emergency issuer/key disablement

Current auth configuration is immutable for the process lifetime. Disabling the configured issuer should fail closed by removing/invalidating the OIDC profile or selecting `RejectAll`, then restarting every instance and verifying protected requests reject. For a signing-key incident, refresh provider metadata and verify on each instance that the compromised key is rejected and an approved replacement key works. Entra's ability to rotate its own signing keys does not replace this application-side exercise. Define incident ownership, deployment/restart order, cache refresh behavior, monitoring, and recovery time objective before production use. Token denylisting and individual-user access-status lookup remain deferred.

Microsoft behavior was checked against these primary references on 2026-12-05:

- [OIDC on the Microsoft identity platform](https://learn.microsoft.com/en-us/entra/identity-platform/v2-protocols-oidc) — discovery and logout endpoints.
- [Access tokens](https://learn.microsoft.com/en-us/entra/identity-platform/access-tokens) — token validation, tenant-independent issuer/key issuer rules, and lifetime context.
- [Access token claims reference](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference) — `sub`, `oid`, `tid`, and token claim semantics.
- [Signing key rollover](https://learn.microsoft.com/en-us/entra/identity-platform/signing-key-rollover) — regular and emergency key rotation.
- [Application and delegated permissions in access tokens](https://learn.microsoft.com/en-us/troubleshoot/entra/entra-id/app-integration/application-delegated-permission-access-tokens-identity-platform) — `roles` vs `scp` behavior.
- [Configurable token lifetimes](https://learn.microsoft.com/en-us/entra/identity-platform/configurable-token-lifetimes) — default, minimum, and CAE-related lifetime constraints.
- [Claims validation](https://learn.microsoft.com/en-us/entra/identity-platform/claims-validation) — identity, tenant, and actor authorization checks.

External provider documentation can change. Recheck these behaviors and the chosen tenant/token configuration before implementation.

## Required architecture decisions before code

1. **Identity key:** preserve the provider-neutral issuer-qualified subject contract `(validated issuer, configured subject claim)` from ADR-0010; review `sub` as the proposed Entra subject mapping and document its pairwise behavior. Treat `oid`/`tid` account correlation as a separate explicit mapping need; no automatic linking or identity-contract redesign is authorized here.
2. **Issuer profile model:** whether to keep one issuer/audience per deployment for Milestone 1D and how future issuer profiles are allowlisted, isolated, and selected without token-controlled discovery.
3. **Claim mapping:** choose Entra v1/v2 API access tokens and the exact tenant claim; define `roles` or `scp` mapping semantics, exact allowlist format, duplicate handling, and no implicit directory-role/group expansion.
4. **Lifetime target:** retain the accepted 5–15-minute target as the objective and determine whether the selected Entra tenant/token flow can meet it in view of the documented 10-minute configurable minimum, default 60–90-minute range, and CAE extended lifetimes. If it cannot, require an explicit review decision on a provider-specific exception before proceeding; do not treat Entra's defaults as meeting the target. No maximum token lifetime check is authorized by this plan.
5. **Key and issuer incident response:** define who disables an issuer, how every instance refreshes/restarts, required old-key rejection/replacement-key acceptance evidence, logging/alerting, and recovery objective.
6. **Logout:** define what “provider logout verified” means for local state, browser SSO session, front-channel behavior, and already-issued tokens. Keep token revocation limitation explicit.
7. **Deployment boundary:** confirm single-tenant first, allowed Entra cloud, TLS/trust roots, issuer-origin constraints, audience, redirect URI, and local versus production binding requirements. Loopback remains current policy until separately reviewed.

## Proposed implementation increments

The first increment should be small, local, and independently testable:

1. **Increment 1 — provider-neutral issuer-profile and mapping contract tests.** Add synthetic tests/specification for immutable, allowlisted issuer profiles using the existing standard JwtBearer and mapper seams. Exercise exact issuer/audience selection, issuer-qualified subject identity, tenant binding, explicit claim allowlists, and malformed/duplicate denial. Do not add Entra packages or live tenant settings. If these tests require changing the scalar configuration model, first document and approve that bounded design change.
2. **Increment 2 — Entra claim-contract fixture.** After decision 3, add synthetic sanitized claim fixtures for the selected Entra token version and exact claim mapping; prove no built-in role, arbitrary group, unknown role, or unmapped scope gains a permission.
3. **Increment 3 — single-tenant Entra staging profile.** Only after explicit approval, wire one tenant-specific issuer/audience and reviewed mapping through the replaceable OIDC adapter. Keep credentials outside source control and preserve `RejectAll` when unset.
4. **Increment 4 — operational verification.** In a dedicated test tenant, verify discovery/TLS, key rotation, issuer/audience/token lifetime, token claim counts/presence without recording token contents, login/logout, per-instance emergency key removal, monitoring, and rollback.
5. **Increment 5 — multi-provider/multi-tenant design.** Separately assess an allowlisted profile registry and tenant-specific policy isolation. Do not make arbitrary or wildcard issuer support a byproduct of the Entra adapter.

### Increment 1 implementation record (2026-12-05)

Completed the contract-test increment in `tests/AgentPlatform.Api.Tests/Security/OidcJwtAuthenticationIntegrationTests.cs`. The tests exercise the existing single-issuer configuration and mapper; no provider registry or multi-issuer runtime path was added.

- Added a mapper test showing an identity accepted under its configured issuer profile is rejected when the validated issuer differs from that one configured issuer.
- Extended the provider-neutral mapping test to assert tenant, issuer, subject, and explicit permission results.
- Extended the synthetic HTTP token scenarios to prove `roles`, `scope`, `scp`, and `groups` claims alone return **403** and do not invoke the model provider. Existing tests continue to prove that only exact configured permission values grant access.
- Existing synthetic integration cases cover wrong issuer; wrong audience including case and trailing-slash variations; missing/empty subject; malformed tenant; conflicting duplicate subject/tenant; and cross-tenant authorization denial. Existing stable-key coverage proves identical subjects under two separately configured issuer profiles produce different issuer-qualified user keys; this is not a multi-issuer host.
- No production source, package, Keycloak setting, Entra setting, credential, default authentication profile, loopback policy, or tool/MCP behavior changed. `RejectAll` remains the default.

Verification:

- `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release --no-restore -p:OutputPath=bin/Release/Milestone1DVerification/` — **132 passed, 0 failed, 0 skipped**.
- `dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release --no-restore -p:OutputPath=bin/Release/Milestone1DBuild/` — succeeded with **0 warnings and 0 errors**.
- A normal restore attempt failed with `NU1301` because the environment could not reach `api.nuget.org`; the successful test/build used the already-restored local packages and isolated ignored output directories. The API running in the ordinary Release output was not stopped.
- An intermediate `BuildProjectReferences=false` test attempt reused stale API output and reported two diagnostics-test mismatches. It was not treated as final verification; rebuilding the test and API projects into the isolated output directory above produced the current-source result of **132/132 passing**.
- `git diff --check` — passed after the test and plan updates.

Decision: this increment establishes and tests the existing adapter contract only. It does not approve Entra claim names/mappings, an issuer-profile abstraction, a different subject key, multi-issuer operation, or any runtime provider support. Those remain review decisions before later increments.

## Security and regression test matrix

| Area | Required coverage |
|---|---|
| Defaults/configuration | No config selects `RejectAll`; partial, ambiguous, duplicate, invalid, or unknown issuer profile fails closed; settings immutable after startup. |
| Discovery/keys | HTTPS discovery; fixed authority; metadata issuer matches exact configured issuer; issuer/JWKS origin restrictions; normal and unknown-`kid` refresh; all approved RS256 keys accepted; unsupported algorithms rejected; removed key is rejected after bounded operational refresh. |
| Token validation | Exact `iss`/`aud`; RS256 signature; `exp` and optional `nbf`; configured clock skew; malformed, expired, wrong issuer/audience, invalid signature, missing subject, and conflicting duplicate claims rejected. |
| Identity/tenant | Stable `(issuer, subject)`; tenant is validated and included in resource scope; mismatched Entra `tid`/issuer denied; cross-tenant resource request denied; no email/UPN identity. |
| Permission mapping | Exact explicit mappings only; no role/group/wids expansion; exact API app role or scope values only after approved contract; malformed `scp`, duplicates, unknown values, and role/scope confusion grant nothing. |
| Web/API/logout | PKCE, exact redirect URI, bearer attached only to protected calls, session cleared on logout, provider end-session exercised manually, post-logout request unauthenticated, fresh login, user/admin permission matrix. |
| Operations/privacy | No tokens or sensitive claims in logs/errors/diagnostics; issuer/key emergency disable exercise on every instance; immutable config change requires restart; test incident and rollback. |
| Boundaries | Loopback-only API binding; no proxy trust added; tool/MCP execution remains disabled; public health endpoint remains explicitly anonymous. |

## Acceptance criteria

- A reviewed ADR/decision records the identity key, Entra token version and exact mapping, tenant model, token lifetime target, logout scope, emergency issuer/key procedure, and allowed Entra cloud.
- The core remains provider-neutral; Entra integration is a replaceable adapter/configuration, not Entra types in application contracts.
- With no profile configured, all protected API operations still fail closed under `RejectAll`.
- A single-tenant profile validates exact issuer/audience, RS256 signature, lifetime, subject, tenant, and explicitly mapped API permissions; unknown claims never grant access.
- Synthetic negative and positive tests pass for wrong issuer/audience, signing key, algorithm, tenant, duplicate claims, role/scope mismapping, missing identity, and cross-tenant access.
- Key refresh/rotation/removal and emergency issuer disablement are tested with recorded per-instance outcomes and no token disclosure.
- User and administrator permission flows pass against the dedicated test tenant; application-local logout and provider-session behavior are separately evidenced; stale JWT limitations are documented.
- API remains loopback-only, production binding is not enabled, tool and MCP execution remain disabled, and no secrets or tenant-specific config are committed.
- Release and operational documents state only verified outcomes. No production readiness claim is made without a separate security/deployment review.

## Risks and deferred capabilities

- Entra default and CAE token lifetimes may exceed the existing short-token preference; a 5-minute policy is below the documented policy minimum. Exact policy behavior needs a tenant-specific proof.
- Entra `roles` and `scp` are not interchangeable with Keycloak's `app_permissions`; confusing directory roles, app roles, delegated scopes, or application-only permissions can grant unintended access.
- Pairwise `sub` identifiers vary across app registrations. Switching identity keys later risks orphaned ownership records; account linking needs a separate explicit design.
- Tenant-independent discovery requires stronger issuer-template, `tid`, and signing-key-issuer validation than the current fixed issuer configuration.
- Emergency key removal can be delayed by per-instance metadata caching; a signing-key provider event alone does not prove application rejection.
- Browser SSO/logout semantics, CAE integration, immediate user-token revocation, token denylisting, dynamic configuration reload, multi-provider runtime, multi-tenant production operation, external network binding, reverse proxies, tool execution, MCP execution, and production deployment are deferred.

## Exit criteria

Milestone 1D planning exits to implementation review only after the seven architecture decisions are resolved, official provider behavior is rechecked, and test/operational acceptance criteria are approved. Implementation is complete only after the criteria above pass in synthetic tests and an approved dedicated Entra test tenant, with separate evidence for app-local logout and provider-session behavior. Passing tests or a successful login alone do not establish production readiness.
