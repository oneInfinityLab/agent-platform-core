# Milestone 1C — Production OIDC/JWT Authentication Implementation Readiness

**Assessment date:** 2026-12-04
**Repository:** `C:\Projects\2026\Presales Agent\agent-platform-core`
**Branch:** `feature/milestone-1c-oidc-authentication`
**Assessment type:** Readiness assessment with 2026-12-04 implementation-gate update.

## 1. Executive summary

The repository has a useful provider-neutral authentication/authorization scaffold, a local mock agent flow, and real Kestrel-based HTTP security tests. It does **not** contain production JWT/OIDC authentication, endpoint metadata policies, a local OIDC test issuer, or a JWT Bearer package. The shipped validator rejects all credentials.

**Current decision: Milestone 1C is authorized but blocked at Gate B.** ADR-0010 was formally accepted on 2026-12-04 and the dedicated implementation branch is active. Gate A now passes the network-binding regression suite. `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 resolves to IdentityModel 8.19.2. Both standard IdentityModel token handlers collapse duplicate raw JSON claim names to the last value, so the accepted rule to reject conflicting duplicate subject and tenant claims cannot be implemented from the authenticated principal. No production OIDC/JWT handler or claim mapper has been added. Stop before authentication implementation until an acceptable standard-handler-compatible fail-closed solution is approved and verified.

The previous binding bypass was removed. Unsafe URL and configuration paths are now rejected irrespective of authentication registration. A Kestrel endpoint guard runs before configured listener callbacks and fails closed if a later callback replaces it; tests cover environment variables, `UseUrls`, URL/port/Kestrel configuration, programmatic external listeners, and guard replacement. Actual test listener addresses are loopback-only. This does not make the application production ready: ownership remains synthetic/in-memory and `/api/health` is public.

## 2. Repository and environment baseline

| Item | Observed state |
|---|---|
| Repository root | `C:\Projects\2026\Presales Agent\agent-platform-core` |
| Current branch | `feature/milestone-1c-oidc-authentication` |
| HEAD | `a1da80c` (`docs: finalize proposed oidc authentication policy`) |
| Local commits ahead of origin | `a1da80c`, `3968e3b` (2 commits); no history operation was performed |
| Working tree before this report | Existing user-owned workspace and untracked architecture documents were preserved; current implementation, test and documentation changes remain uncommitted and unstaged. |
| Existing report | Absent before creation |
| SDK/runtime | .NET SDK 10.0.404; ASP.NET Core and .NET runtimes 10.0.15 are installed |
| Target framework | Both API and test project target `net10.0` |
| Solution/build entry points | No `.sln` or `.slnx`; use the two project paths below |
| Configuration files | No `appsettings*.json`, launch settings, `global.json`, NuGet config, or package lock file found at repository paths |
| JWT/OIDC dependency | `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 selected and resolved; IdentityModel resolves to 8.19.2 |

Projects and direct packages:

- `src/AgentPlatform.Api/AgentPlatform.Api.csproj`: `Microsoft.SemanticKernel.Abstractions` 1.82.0; resolved 1.82.0. Its transitive packages from the existing assets are Microsoft.Extensions.AI 10.5.0/10.5.2, Microsoft.Extensions.VectorData.Abstractions 10.5.2, Microsoft.Bcl.HashCode 1.1.1, and System.Numerics.Tensors 10.0.6.
- `tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj`: Microsoft.NET.Test.Sdk 17.13.0, Moq 4.20.72, xunit 2.9.3, xunit.runner.visualstudio 3.1.5; these resolved at the requested versions.
- `dotnet list package --include-transitive --no-restore` was used to inspect existing resolved packages without restoring. NuGet reachability and a new JWT package restore were not tested.

Existing documented commands:

```text
dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
```

The two pre-existing local commits remain in ancestry and HEAD is `a1da80c`; the branch contains two commits ahead of `origin/feature/solution-skeleton`. Current verification for the partial increment: API Release build succeeded with 0 warnings and 0 errors; full API test suite passed 43 tests; the focused authorization/network group passed 28 tests; duplicate-claim behavior tests passed 3 tests while asserting the observed last-value collapse. Frontend work is outside this milestone.

**Documentation path discrepancies:** the requested `docs/architecture/architecture.md` and `docs/roadmap.md` do not exist. Their repository equivalents are `docs/architecture/system-overview.md` and `docs/roadmap/README.md`. The roadmap's current security milestone wording still says loopback is enforced only while reject-all is active / based on trusted registrations; that stale wording conflicts with ADR-0010 and REV-007. It was not changed because this task forbids roadmap edits.

## 3. Existing implementation inventory

| File | Current responsibility and guarantees | Limitation / Milestone 1C change |
|---|---|---|
| `src/AgentPlatform.Api/Program.cs` | Creates `WebApplicationBuilder`, delegates composition, runs app. | No authentication schemes or OIDC config. Likely needs no direct change if composition stays in `AgentPlatformApplication`. |
| `src/AgentPlatform.Api/AgentPlatformApplication.cs` | DI registration; custom request middleware; maps the two endpoints. Route validates message (nonempty, max 4,000), resource id (max 256), checks `agent:respond` and calls orchestrator only after authorization. | Add standard auth/authorization middleware and explicit route classification. Preserve the current application authorizer checks before the model call. |
| `src/AgentPlatform.Api/Security/IRequestIdentityValidator.cs` | Raw bearer-token validation interface; reject-all implementation always returns null; public marker identifies a “trusted” validator. | Replace its production raw-token path with the standard handler; retain a reject-all **authentication scheme** when OIDC is absent. Test-only identity injection must not be production-selectable. |
| `src/AgentPlatform.Api/Security/RequestAuthenticationMiddleware.cs` | Reads `Authorization: Bearer`, calls validator, establishes context on success; catches validation exceptions and fails closed without logging them. | Replace with a narrow mapper that runs only after ASP.NET authentication and maps authenticated principal claims. Do not parse/validate JWTs here. |
| `src/AgentPlatform.Api/Security/AuthenticatedIdentity.cs` | Public immutable app identity type, internal constructor; contains `UserId`, `TenantId`, permissions. Its constructor is not publicly callable. | Keep framework types out of the app layer. Current `UserId` does not carry issuer/subject separately; ensure the mapped stable identity is the validated `(issuer, subject)` pair, without email-based IDs. Minimal extension of this contract is needed if downstream access-status work must retain both values. |
| `src/AgentPlatform.Api/Security/ValidatedIdentityData.cs` | Provider-neutral immutable user/tenant/permission data with frozen permissions. | No production claim mapper added; duplicate singular claim values are collapsed by both tested IdentityModel handlers. |
| `AuthenticationContext.cs`, `IAuthenticationContextAccessor.cs` | Scoped identity context; internal `Establish` creates `AuthenticatedIdentity`; app services consume accessor/type without HTTP types. | Preserve the abstraction; only the trusted API boundary mapper should establish it. |
| `IApplicationAuthorizer.cs`, `DenyByDefaultApplicationAuthorizer.cs` | Provider-neutral deny-by-default permission/resource checks; identity required; permission exact-match; resource owner and tenant checked after lookup. | Preserve and test for the real JWT path; no automatic role/group conversion. |
| `IResourceOwnershipLookup.cs`, `InMemoryResourceOwnershipLookup.cs` | Authoritative-lookup seam and immutable synthetic owner/tenant data; missing ownership denies resource access. | Keep the seam; in-memory values are not production storage and this task does not expand scope to persistence. |
| `src/AgentPlatform.Api/Agents/AgentOrchestrator.cs` | Re-authorizes before invoking `IModelProvider`. | Preserve the second operation boundary; verify denied JWT requests never call the model. |
| `ApiNetworkBindingPolicy.cs` | Checks configured URLs, host URL settings, HTTP/HTTPS port keys, Kestrel endpoint URLs, and programmatic listeners; defaults to `127.0.0.1:5080`. | Gate A implementation is complete; options callback replacement fails closed. Actual bound-address regression coverage is in the authorization integration fixture. |
| `tests/AgentPlatform.Api.Tests/Security/AuthorizationTests.cs` | Real Kestrel ephemeral-port integration tests, with an in-file `TestHost`, test validators, mock model, and captured logger. Covers missing/invalid identity, 401/403, spoofing, cross-user/tenant, model call ordering, logging, and several binding paths. | Replace fake-validator auth scenarios with local signed JWT/OIDC integration coverage; retain relevant assertions. Remove/change the test that expects external binding success. |
| `tests/AgentPlatform.Api.Tests/` | Existing test project now contains standard IdentityModel duplicate-claim behavior evidence tests. | No local OIDC issuer, JwtBearer HTTP integration fixture, or test-server package exists; production authentication is blocked at Gate B. | Full API suite passes; duplicate-claim tests demonstrate last-value collapse. |

Application/domain-facing code uses `AuthenticatedIdentity`, `IApplicationAuthorizer`, `IResourceOwnershipLookup`, and agent abstractions. It does not currently depend on `ClaimsPrincipal`, `HttpContext`, JwtBearer, or provider SDK types. Keep the new principal mapper inside the API adapter boundary.

## 4. Authentication architecture assessment

**Current state:** custom raw-token validator/middleware, reject-all default, scoped context, manual route authorization, and a second orchestrator authorization. No `AddAuthentication`, `AddJwtBearer`, `UseAuthentication`, `UseAuthorization`, authentication scheme, policy, or provider configuration is present. The selected JwtBearer package is pinned but no authentication runtime code has been added.

**Required target:** standard ASP.NET Core JWT Bearer handler with OIDC discovery from a fixed configured issuer. Use `UseAuthentication` then the identity-mapping boundary then `UseAuthorization`. Keep identity and resource authorization contracts provider-neutral. Keep reject-all as the no-provider default; if OIDC settings are partially present or invalid, fail startup rather than silently falling back. A test authentication scheme must exist only in test composition.

The official .NET 10 `JwtBearerOptions` API documents `Authority`, `Audience`, `ConfigurationManager`, `MapInboundClaims`, `SaveToken`, `IncludeErrorDetails`, `RequireHttpsMetadata`, `RefreshOnIssuerKeyNotFound`, and the standard bearer handler's token validation settings. The official ASP.NET Core configuration guidance shows `AddJwtBearer`, explicit `TokenValidationParameters`, and `MapInboundClaims = false`. `TokenValidationParameters` exposes `ValidAlgorithms`, `ClockSkew`, issuer/audience/lifetime/signature validation flags, and audience comparison controls. These APIs fit the design, but the exact selected package/transitive IdentityModel versions must be resolved and compiled before relying on each property.

Represent configuration with a small startup-validated options object, for example `Authentication:Oidc:{Issuer,Audience,SubjectClaimType,TenantClaimType,PermissionClaimType,PermissionMap}`. These are *keys only*, not proposed actual values. Do not add an `Enabled=true` Boolean as a trust assertion. No auth configuration means reject-all; a partial configuration block fails startup; a complete configured provider enables JwtBearer. Bind once at startup and disallow reload.

At minimum explicitly configure:

- `Authority`/fixed discovery address and one `Audience`; exact `ValidIssuer` and `ValidAudience`; singular configured issuer/audience only.
- `ValidateIssuer`, `ValidateAudience`, `ValidateIssuerSigningKey`, `ValidateLifetime`, `RequireExpirationTime`, and `RequireSignedTokens` true; `ClockSkew = TimeSpan.FromSeconds(60)`.
- `ValidAlgorithms` containing only RS256. Do not combine with a custom `AlgorithmValidator`, which overrides the allowlist behavior in current IdentityModel API docs.
- `MapInboundClaims=false`, `SaveToken=false`, `IncludeErrorDetails=false`, `RequireHttpsMetadata=true`, and `RefreshOnIssuerKeyNotFound=true` explicitly.
- Exact audience comparison: current IdentityModel API docs state case-sensitive audience comparison is the default, but trailing slash is ignored by default. If the resolved version supports `IgnoreTrailingSlashWhenValidatingAudience`, set it false and assert exact-match behavior in tests; also explicitly assert case handling. Do not assume `ValidAudience` alone satisfies the accepted exact-audience requirement.

The configured permission map must be explicit and case-sensitive. `sub` must be present and nonempty; conflicting repeated `sub`/tenant values reject identity. Identical permissions deduplicate; malformed, unknown, role/group/scope, and wildcard values grant nothing unless an exact value is expressly mapped from the configured permission claim type. Do not auto-link users by email, username, or equal subject across issuers.

## 5. Endpoint and network security audit

### Endpoint inventory

| Endpoint | Current exposure / behavior | Required classification |
|---|---|---|
| `GET /api/health` in `AgentPlatformApplication.cs` | Public; returns only `{ "status": "ok" }`; no secrets, tenant data, auth config, or infrastructure details. | Explicit `.AllowAnonymous()`. Keep it liveness-only; readiness/config diagnostics must not expose provider details publicly. |
| `POST /api/agent/responses` in `AgentPlatformApplication.cs` | No ASP.NET endpoint policy; custom handler returns 401 without identity, 403 without operation/resource authorization; body identity fields are ignored; orchestration re-checks authorization before model invocation. | Explicit authenticated endpoint policy plus existing application permission/resource checks. |

`rg` inventory found no other `MapGet/MapPost/MapPut/MapDelete/MapGroup` endpoints. There is no fallback authorization policy or endpoint coverage test. Add an authenticated fallback policy and explicit endpoint metadata, and add a test that every mapped route is classified protected or anonymous. If a future route lacks classification, fail the coverage test. Do not rely on authentication middleware alone.

### Binding paths and finding

The policy checks `urls`, host `ServerUrlsKey`, `http_ports`/`https_ports` in config and host settings, and `Kestrel:Endpoints:*:Url` (rejecting incomplete configured endpoint objects). It also installs a Kestrel options callback before listener configuration and verifies that the callback was not replaced. Tests exercise app/host/command-line/environment values, `UseUrls`, port settings, Kestrel endpoint config, and preconfigured programmatic `Listen` calls.

**Gate A implementation:** the trusted-authentication early return and external-binding success test have been removed. The endpoint guard rejects a programmatic external listener during host composition, before Kestrel attempts to bind, and the post-configure check rejects replacement of that guard.

The focused integration suite currently passes 28 authorization/network tests, including app/host/command-line/environment URL settings, `UseUrls`, HTTP/HTTPS port settings, Kestrel endpoint config, incomplete endpoints, trusted-auth registration, programmatic external listeners, guard replacement, and loopback-only listener addresses. Do not add forwarded-header or reverse-proxy support. Loopback is not a complete network security boundary if another local proxy/container ingress exposes it.

**Gate B blocker:** signed JWTs with repeated raw JSON `sub`, tenant, and permission property names were evaluated using the resolved `JsonWebTokenHandler` 8.19.2 and `JwtSecurityTokenHandler` 8.19.2. Both expose only the last value in the authenticated claims. Since the accepted rule requires rejecting conflicting duplicate singular claims and the execution plan forbids a custom JWT parser, application-level claim mapping cannot distinguish the conflicting values. No acceptable handler-compatible fail-closed approach is known or implemented; production authentication must remain stopped pending resolution.
## 6. OIDC metadata and signing-key trust assessment

- **Discovery:** fixed deployment-configured HTTPS authority only. Validate discovery metadata `issuer` exactly against configured issuer. No token-controlled `iss` network destination, wildcard issuer, or arbitrary metadata URL.
- **JWKS:** follow the validated discovery document's `jwks_uri`. Do not assume same-host is universal. Review any off-origin JWKS host and constrain trust explicitly (HTTPS and an operator-reviewed destination rule); do not trust an arbitrary token-supplied endpoint.
- **Algorithm and signature:** allow only RS256; require signed tokens and signature-key validation. Do not let token header select or expand algorithms.
- **Unknown key:** current `JwtBearerOptions` documentation states `RefreshOnIssuerKeyNotFound` is enabled by default, but configure it explicitly. Refresh is not guaranteed to succeed and must not cause fallback to untrusted metadata.
- **Known removed key:** a key already cached as trusted may continue to validate tokens while present in effective cached configuration. Removal propagation depends on metadata refresh, CDN/provider behavior, last-known-good configuration, and each instance. A known-key compromise may not trigger the same refresh path as an unknown `kid`.
- **Initial network failure:** with no trusted discovery configuration, no credential can be accepted; health liveness can remain available. After a trusted configuration has been loaded, refresh failure and use of cached/last-known-good configuration are framework-version and policy dependent. Do not equate metadata outage with either unconditional acceptance or immediate fail-closed key removal; test the actual chosen behavior.
- **Library/version boundary:** the API project pins `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15; restored assets resolve the IdentityModel packages to 8.19.2. The exact package XML confirms `ValidAlgorithms`, `ClockSkew`, `IgnoreTrailingSlashWhenValidatingAudience`, `LogTokenId`, and `LogValidationExceptions` are available. JwtBearer 10.0.15 exposes `MapInboundClaims`, `SaveToken`, `IncludeErrorDetails`, `RequireHttpsMetadata`, and `RefreshOnIssuerKeyNotFound`. No effective JwtBearer options are configured because production authentication code is blocked.
- **Exact audience nuance:** the resolved IdentityModel 8.19.2 XML confirms `IgnoreTrailingSlashWhenValidatingAudience` exists and defaults to `true`; setting it to `false` is available. Case-sensitive comparison is the documented default. No application authentication options or end-to-end exact-audience tests have been implemented while Gate B remains blocked.
- **Log controls:** current IdentityModel API docs show token-ID and validation-exception logging controls. Review exact resolved defaults and event payloads; disable token-ID logging if unnecessary and prove logs contain no token, private key, client secret, sensitive claim values, or unnecessary personal data. `IncludeErrorDetails=false` protects responses but is not a logging policy.

### Verified API surface versus assumptions

Verified from the restored local package API XML and project assets: JwtBearer 10.0.15 exposes the required configuration properties and resolves IdentityModel 8.19.2; `TokenValidationParameters` in 8.19.2 exposes the audience slash and algorithm controls. NuGet package metadata confirms JwtBearer 10.0.15 targets .NET 10.0. Those API surfaces are available, but production option configuration remains blocked.

Not yet verified for this checkout: effective JwtBearer options, exact issuer/audience behavior in an OIDC pipeline, metadata/key refresh behavior, and provider-specific metadata/JWKS behavior. Duplicate raw JSON singular-property behavior is verified and blocked as described above.

## 7. Local simulated OIDC test infrastructure

**Recommendation: extend the existing API test project and Kestrel fixture; do not create a new project initially.** `AuthorizationTests.TestHost` already runs a real `WebApplication`/Kestrel listener on an ephemeral loopback port. Add a disposable `SimulatedOidcIssuer` test fixture that starts a loopback HTTPS discovery/JWKS endpoint with an ephemeral test certificate's discovery document and JWKS.

Fixture properties:

- Per-test/fixture ephemeral RSA signing keys, generated in memory; never persist private keys or real secrets.
- Discovery issuer exactly matches the test API option; metadata points to a local JWKS endpoint; configurable audience is used only in synthetic JWTs/API options.
- Mutable test key set for overlap, replacement, removal and unknown `kid` scenarios; isolate each configuration manager to avoid shared cache contamination.
- Switchable invalid issuer metadata, malformed JSON/JWKS, endpoint error, delay, and unavailable endpoint.
- API requests and metadata fetches remain local. Keep `RequireHttpsMetadata=true`; trust only the fixture certificate in a test-only backchannel/client. Never turn off HTTPS metadata validation, including in tests. Do not call a public issuer or use real credentials.
- Keep tests deterministic: ephemeral ports, isolated fixture state, controlled refresh settings, and serial execution for tests mutating key state if parallelism could race.

Use the standard JwtBearer handler against the loopback HTTPS fixture. Any custom backchannel trust rule must be scoped to the fixture certificate and test composition only; retain a real local TLS discovery/JWKS integration test. Negative options tests must reject HTTP metadata. The existing project has no WebApplicationFactory/TestServer package; a separate test project is not justified unless the fixture later becomes shared across several test assemblies.

The fixture must specifically prove that duplicate singular claims survive into the validated principal or are rejected by the selected handler. If the selected token handler collapses duplicate JSON names, the mapper cannot safely infer the conflict from `FindFirst`; test the exact raw-token cases without writing a custom JWT parser, then choose a framework-supported fail-closed strategy or block implementation on that claim requirement.

## 8. Security and integration test matrix

| Area / test | Level | Expected outcome |
|---|---|---|
| Missing bearer token; malformed token; invalid signature | Kestrel integration | 401; model provider not called |
| Expired token; future `nbf`; wrong issuer; wrong audience; unsupported/unsigned/symmetric algorithm | JwtBearer integration | 401; exact validation settings asserted |
| Unknown `kid`; metadata unavailable before first successful configuration; invalid metadata issuer | Local issuer integration | No token accepted; no untrusted fallback; generic response |
| Metadata refresh outage after a good cache; known removed key; cache/LKG behavior | Local issuer integration plus operational exercise | Behavior matches documented selected-version policy; emergency removal never inferred from restart |
| HTTPS metadata requirement | Options unit/startup plus config validation | Production configuration rejects non-HTTPS discovery; local HTTP allowed only in isolated test composition if needed |
| Missing subject; conflicting duplicate subject | Mapper unit and signed-token integration | Reject identity; duplicate-preservation behavior proved on resolved handler |
| Conflicting duplicate tenant; missing tenant required by scope | Mapper/resource integration | Reject identity or deny tenant-scoped operation; no model call |
| Duplicate identical permissions; malformed, unknown permission | Mapper unit | Deduplicate; grant nothing for malformed/unmapped values |
| Role/group/scope-only and wildcard permission | Mapper unit and HTTP integration | No implicit grant; 403/no model call |
| Valid identity missing `agent:respond` | HTTP integration | 403; no model call |
| Cross-user/cross-tenant, spoofed owner/user/tenant/permission body fields, missing owner record | HTTP integration | 403; body never supplies authoritative identity/ownership; no model call |
| Valid permitted request to mock path | HTTP integration | 200 only through trusted test-issued JWT and authorized resource path |
| Authorization before model invocation | HTTP integration with strict mock | Verify zero model calls for each denied case |
| Health endpoint disclosure | HTTP integration | Anonymous liveness returns only approved fixed status; no configuration/issuer/tenant/infrastructure detail |
| Every route classification | Endpoint inventory test | `/api/health` is explicitly anonymous; protected routes require auth; new unclassified route fails test |
| Loopback default, loopback URL accepted, external IP/wildcard rejected | Host composition + started-host integration | Only loopback listener addresses; external config fails before serving |
| URL app/host/command-line/environment, HTTP/HTTPS ports, Kestrel endpoint and incomplete endpoint | Parameterized composition tests | Reject external or ambiguous binding in all paths |
| Trusted auth registration with each unsafe binding path | Composition tests | Still rejected; remove current success test |
| Programmatic Kestrel listener registration | Host integration/architectural test | Prove it cannot bypass enforcement or explicitly reject unsupported custom listener configuration |
| Credential and identity log redaction, correlation | Captured logger integration | No bearer, raw JWT/payload, private key, secret, sensitive claims, token ID or unnecessary PII |
| Config missing, partial, malformed, contradictory; config reload attempt | Options/startup test | No provider config retains reject-all; partial/invalid provider config fails startup; runtime reload has no effect |
| Valid key, replacement key, compromised-key removal | Local issuer integration | Replacement accepts; all instances reject removed key before resume |

Separate unit tests for deterministic claim mapper/options policy from full HTTP tests of middleware, endpoint metadata, and model invocation. Key-removal fleet coverage, actual provider publication delay, operator isolation, and all-instance verification are operational exercises; unit tests alone cannot establish those guarantees.

## 9. Logging, diagnostics, and operational readiness

- **Authentication failures:** generic 401 and standard challenge; do not return validation exception details. No raw token, JWT payload, private key, OAuth client secret, sensitive claim, or unnecessary PII in logs/responses.
- **Authorization failures:** 403 for authenticated but unauthorized; log bounded event category/reason and correlation identifier only where useful. Do not log the full principal or claim values.
- **Correlation:** use the server request trace/correlation ID; do not add a correlation system unless absent requirements justify it. Verify that exception paths do not serialize credentials.
- **Configuration:** on startup failure report a safe setting name and validation category (for example missing issuer), not secret-bearing configuration values. Never log the complete bound options object.
- **Metadata/key refresh:** record bounded event ID, outcome, and instance/config version; avoid tokens and key material. Review actual JwtBearer/IdentityModel log behavior and options on the resolved package. Do not expose a public endpoint listing keys, metadata, issuer configuration, or readiness internals.
- **Health:** `/api/health` is public liveness only and returns the fixed status. Readiness, if needed later, is a separate operational surface and must not disclose issuer, tenant, signing-key identifiers, or sensitive dependency state publicly. Invalid required startup config should prevent serving rather than report ready.
- **Emergency procedure:** keep affected API instances out of traffic and stopped/isolated while key trust is unverified; use supported refresh; inspect effective validation keys for every active instance; test synthetic old-key rejection and approved replacement-key acceptance; record coverage/version/time/approval without secrets; resume only when every serving instance passes. If issuer-wide trust is compromised, keep the issuer disabled until independently re-established. Restart alone is never proof.
- **Residual operating limits:** loopback is not a full network security boundary when a local proxy/container port mapping exposes it. Reverse-proxy support is out of scope. In-memory ownership and current public health route also prevent a production-readiness claim.

## 10. Architecture and scope compliance

| Requirement | Milestone 1C status |
|---|---|
| One issuer and one audience | Required |
| Standard JWT Bearer/OIDC discovery | Required |
| Provider-neutral identity | Required |
| Explicit subject/tenant/permission mapping | Required |
| Deny-by-default authorization and resource scope | Required |
| Loopback-only regardless of authentication | Required; current code/test gap must be fixed |
| Local simulated OIDC tests | Required |
| Immediate individual JWT revocation | Deferred |
| Online application user-status lookup / token denylist / introspection | Deferred |
| Multi-provider runtime support | Deferred; long-term direction accepted |
| Cross-provider account linking | Out of scope; separate proof/authorization/audit/recovery design required if proposed later |
| MCP execution and general tool execution | Out of scope and remain disabled |
| Reverse-proxy/forwarded-header support | Out of scope |

Do not expand Milestone 1C to persistent ownership, account linking, online revocation, tool execution, MCP, Azure/Entra-specific integration, proxy exposure, or production deployment hardening.
## 11. Proposed file-level implementation plan

| File | Intended change | Reason / dependency | Related tests |
|---|---|---|---|
| `src/AgentPlatform.Api/AgentPlatform.Api.csproj` | Pin `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15. | Package selection and restore are complete; runtime authentication is not implemented due to the duplicate-claim blocker. | Release build passes; no effective JwtBearer options exist yet. |
| `src/AgentPlatform.Api/Security/ApiNetworkBindingPolicy.cs` | Remove trusted-auth early return; validate all configuration regardless of auth; set default loopback; reject external/incomplete endpoint configuration. Define how unsupported programmatic listeners are blocked or detected. | Mandatory accepted loopback rule. | Expand URL/ports/Kestrel/environment/trusted-registration theory; real bound-address integration test. |
| `src/AgentPlatform.Api/AgentPlatformApplication.cs` | Register immutable validated OIDC options; register reject-all scheme when OIDC is absent, JWT Bearer only when complete valid config is supplied; compose middleware in order; add fallback auth policy and endpoint metadata. | Standard ASP.NET pipeline and fail-closed default; preserve existing manual permission/resource checks. | Production scheme/composition tests; endpoint classification; HTTP 401/403 and model-call assertions. |
| New `src/AgentPlatform.Api/Security/OidcAuthenticationOptions.cs` (or one small configuration class in existing security folder) | Define issuer, audience and claim/permission mapping inputs; validate presence/shape at startup; no real values in repository config and no reload. | Prevent partial/unsafe configuration and avoid configuration-only trust flags. | Options validation for absent, partial, malformed, contradictory and valid synthetic settings; reload test. |
| New API-boundary principal mapper (and only if needed a thin middleware) | Consume only `HttpContext.User` after successful JwtBearer validation; enumerate configured claims; reject missing/conflicting singular claims; dedupe identical permissions; map exact allowlist; establish provider-neutral context. | Keep HTTP and token types out of application contracts; no custom parsing/crypto. | Mapper unit tests and duplicate-claim signed-token integration tests. |
| `src/AgentPlatform.Api/Security/RequestAuthenticationMiddleware.cs`, `IRequestIdentityValidator.cs` | Retire raw-token validation from production path; remove only if no remaining uses. Preserve a standard reject-all auth scheme for unconfigured default rather than passing raw bearer strings to a validator. | ADR-0010 calls for `UseAuthentication`/`UseAuthorization`, not custom JWT validation. | Ensure production registration rejects all without configured OIDC; test handler cannot be selected in production. |
| `AuthenticatedIdentity.cs`, `ValidatedIdentityData.cs`, `AuthenticationContext.cs` | Keep restricted construction; represent validated issuer and subject sufficiently to maintain the stable pair. Preserve current permission immutability and context boundary. | Existing `UserId` is a plain string and has no explicit issuer/subject fields; provider-neutral future status key needs both. | Mapper identity tests, public-constructor test, same subject/different issuer separation unit test. |
| `src/AgentPlatform.Api/AgentPlatformApplication.cs` endpoint maps | Mark health `.AllowAnonymous()` and expose only fixed liveness; require authentication for agent response; keep `agent:respond` and resource/tenant checks before orchestration. | Current routes have no ASP.NET endpoint authorization metadata. | HTTP endpoint inventory/classification and health disclosure tests. |
| `tests/AgentPlatform.Api.Tests/Security/AuthorizationTests.cs` | Replace validator-token test paths with real locally signed access tokens; remove external-binding-success expectation; retain authorization-before-model, spoofing, ownership, log-redaction checks. | Existing Kestrel fixture is suitable but uses fake validators, not JWT. | Security matrix in Section 8. |
| New `tests/AgentPlatform.Api.Tests/Security/SimulatedOidcIssuer.cs` (or fixture alongside test class) | Host synthetic HTTPS-equivalent/local metadata and JWKS behavior on loopback with ephemeral keys, rotation and failure modes. | No public IdP or dedicated test server infrastructure exists; current Kestrel test host can be extended. | Discovery, key rotation/removal, metadata outage/issuer mismatch tests. |
| Test project `.csproj` | Direct IdentityModel 8.19.2 references support the signed duplicate-claim behavior proof. | Added test references align with JwtBearer 10.0.15 resolved runtime dependencies. | Restore and Release test pass. |
| `Program.cs` | No change expected if options and middleware remain composed in `AgentPlatformApplication.Build`; change only if startup configuration validation requires a separate host hook. | Avoid unnecessary composition duplication. | Startup tests via same program composition. |

No domain-wide abstraction redesign is recommended. Keep `IApplicationAuthorizer`, `IResourceOwnershipLookup`, and `IAgentOrchestrator`; do not add user-status, revocation, tool, or provider registries in Milestone 1C.

## 12. Dependencies and prerequisites

1. **Complete:** ADR-0010 is Accepted and bounded Milestone 1C implementation is authorized.
2. **Complete:** JwtBearer 10.0.15 is pinned and restored; it resolves IdentityModel 8.19.2.
3. **Complete:** remove the trusted-authentication loopback bypass and external-binding success test; focused environment/configuration/programmatic listener tests pass.
4. **Blocked:** duplicate JSON claim behavior is verified against both standard handlers at 8.19.2; they collapse conflicting `sub`/tenant values to the last value. Stop until a standard-handler-compatible fail-closed approach is verified; do not add a custom JWT parser.
5. **Configuration values:** no issuer URL, API audience, or provider claim names are supplied. They are not needed to implement a synthetic local test issuer, but must be supplied and reviewed before any deployment accepts a real issuer.
6. **No secret prerequisite for validation-only:** public JWKS signature validation ordinarily needs no client secret. Do not add one unless a separately approved feature such as introspection requires it.
7. **No production readiness implication:** ownership remains in-memory, health is public, reverse-proxy protection is absent, and no real issuer has been integrated. Those remain explicit deployment limitations outside this auth milestone.

## 13. Risks and mitigations

| Risk | Mitigation / evidence required |
|---|---|
| Trusted-auth marker accidentally opens an external listener | Unconditional loopback enforcement plus all-path tests with trusted registration. |
| Audience “exactness” is weaker than intended due to trailing-slash equivalence | Inspect resolved `TokenValidationParameters`; disable trailing-slash normalization if supported; test slash and case variants. |
| Duplicate claims are collapsed or normalized by the JWT handler | Signed-token tests against exact package; reject ambiguity without custom parsing. This is a gating technical proof. |
| Cached metadata still trusts a compromised known key | Test selected cache/LKG behavior; isolate all instances; verify effective key removal and old/new token outcomes per instance. |
| Metadata/JWKS host is off-origin | Explicitly review/constrain destination trust; never allow token-controlled discovery. |
| Framework defaults or transitive versions drift | Pin direct package, inspect resolved assets, assert effective options and upgrades in tests. |
| Test scheme or synthetic issuer leaks into production | Separate test composition; production composition test asserts no test scheme and reject-all default. |
| Claim-role expansion grants extra access | Exact allowlist mapping; no implicit role/group/scope/wildcard conversion. |
| Framework logging exposes token IDs or validation detail | Review resolved defaults and captured logs; disable unnecessary token-ID/PII diagnostics; keep responses generic. |
| Documentation says more than code guarantees | Keep README/roadmap/handoff update for a later authorized docs change; report current roadmap conflict and do not claim completion until verification passes. |
| Production deployment inferred from successful JWT authentication | Keep loopback, synthetic owner storage, public liveness and reverse-proxy limitations visible; no production-readiness claim. |

## 14. Acceptance criteria

Milestone 1C is complete only when all of the following are verified:

- Standard JwtBearer/OIDC discovery is used; no custom parser, signature verifier, JWKS client, or token issuer exists.
- No configured provider uses reject-all. Partial/invalid configured values fail startup. Config is immutable after startup.
- Exactly one configured issuer/audience; exact issuer/audience; HTTPS metadata; RS256-only; signature, expiration, not-before and lifetime checks; 60-second skew; explicit required handler options.
- Audience comparisons meet exact case and trailing-slash semantics for the selected IdentityModel version.
- `sub` required; conflicting duplicate `sub`/tenant rejected; identical permission duplicates deduplicated; malformed/unmapped/role/group/scope/wildcard claims grant nothing absent exact allowlisting.
- Stable provider-neutral user identity is validated issuer plus subject; no email-based identity or cross-provider linking.
- Authorization is deny-by-default, endpoint-classified, tenant/resource-scoped, and checked before orchestration/model invocation.
- Health is explicitly anonymous and reveals only fixed liveness. All other current endpoints are explicitly protected.
- Loopback enforcement succeeds under every supported configuration, including trusted JwtBearer registration; no forwarded-header/proxy behavior is added.
- Local simulated OIDC tests cover auth, claims, metadata, key lifecycle and failures with ephemeral synthetic keys and no public IdP.
- Logs/responses do not reveal credentials, token data, sensitive claims, keys, secrets or unnecessary personal data.
- Release build, full API tests, relevant security integration tests, options tests, and `git diff --check` pass after implementation; results are reported from actual executions.
- Tool/MCP execution, online user revocation, token denylist, multi-provider runtime, and account linking remain absent.
- ADR-0010 is formally approved before implementation is considered authorized; successful tests do not substitute for approval.

## 15. Recommended implementation sequence

1. **Complete:** ADR-0010 formally accepted and bounded Milestone 1C implementation authorized.
2. **Complete:** pin `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15; restore confirms IdentityModel 8.19.2.
3. **Complete:** enforce loopback unconditionally; 28 focused authorization/network integration tests pass across configuration and programmatic listener paths.
4. **Blocked before implementation:** test standard-handler duplicate-claim behavior against the resolved IdentityModel version.
5. **Blocked:** both standard IdentityModel handlers collapse duplicate singular claim properties to the last value. Find and verify an acceptable standard-handler-compatible fail-closed approach; do not write a custom parser.
6. Once Gate B is resolved, implement reject-all authentication, explicit middleware/policies, immutable OIDC options, claim mapping, and local simulated OIDC tests.
7. Then verify key refresh/removal behavior, logging, effective options, endpoint coverage, and actual loopback listener addresses.
8. Update setup/security/roadmap/handoff documents from verified behavior. Keep tools and MCP disabled and do not enable external binding.

## 16. Explicitly out of scope

- Immediate revocation of an already-issued individual JWT, user-status endpoint/service, introspection, token denylist.
- Multiple issuers in one runtime, cross-provider account linking, automatic email/username linking.
- MCP execution, general tool execution, Azure/Entra-specific integration, secrets for an unapproved provider flow.
- Reverse-proxy or forwarded-header support, external listener binding, persistent ownership storage.
- GenUI, OpenUI, Solutions Advisory, frontend changes, and unrelated abstractions.

## 17. Unresolved questions

- Package choice is pinned to JwtBearer 10.0.15 and resolves IdentityModel 8.19.2; NuGet restore succeeded. Does a standard handler-compatible fail-closed mechanism exist to reject duplicate singular JSON claim names before IdentityModel collapses them? This is the Gate B blocker; custom JWT parsing is not allowed.
- Which issuer, API audience, subject/tenant/permission claim names and permission value map will the deployment supply? Do not put guessed values in source or public samples.
- Does the selected token handler preserve duplicate singular claim values after validation so conflicts can be rejected without custom parsing?
- Which fixed off-origin JWKS destinations, if any, does the selected provider require, and what egress/destination constraint is acceptable?
- What refresh/LKG/cache behavior and response to metadata outage will the exact selected versions provide? Test before setting operational expectations.
- What operational mechanism can inspect effective trusted key identifiers/fingerprints per instance without exposing them publicly? This must support REV-007's emergency procedure.
- Who supplies/configures the real issuer, and how will deployment-specific metadata/JWKS health be monitored? No production provider values are available in this checkout.
- Existing in-memory ownership and public health endpoint remain non-production limitations; replacing them is outside Milestone 1C.

## 18. Pre-implementation readiness classification and final decision (historical)

| Area | Classification | Basis |
|---|---|---|
| Repository/environment discovery | Ready | Correct checkout; .NET 10 SDK/runtime available; projects and direct/resolved packages identified. |
| Provider-neutral identity/authorization foundation | Ready with prerequisites | Existing contracts and checks are useful; issuer+subject representation and real mapper tests needed. |
| OIDC/JWT package/API implementation | Blocked at Gate B | JwtBearer 10.0.15 resolves to IdentityModel 8.19.2; both standard IdentityModel handlers collapse duplicate singular claim names. |
| Claims and permission mapping | Blocked | Conflicting duplicate subject/tenant claims cannot be rejected from the validated principal; custom JWT parsing is prohibited. |
| Endpoint authorization coverage | Blocked | No ASP.NET auth metadata/fallback policy; only manual route checks; health lacks explicit `.AllowAnonymous()`. |
| Network binding | Ready for Milestone 1C | Loopback enforcement is unconditional and 28 focused tests pass; actual test listener addresses are loopback. |
| Local OIDC test infrastructure | Ready with prerequisites | Existing Kestrel fixture is reusable; no simulated issuer/signing-key fixture exists. |
| Key-removal operational proof | Blocked for production use | No JWT handler/key observability exists; actual provider/library/fleet procedure is not implemented or verified. |
| Production deployment readiness | Not ready / out of scope | No real issuer config, persistent owner data, external network controls, or production operations. |

**Historical overall status: Partially complete and blocked before authentication implementation.** The current implementation outcome is recorded at the end of this document and supersedes this pre-implementation assessment. At that time, Gate A was complete and package resolution succeeded, while Gate B had found that standard IdentityModel collapsed conflicting duplicate claims. No production issuer values were configured. Synthetic ownership, public liveness, absent reverse-proxy protection, and disabled tool/MCP execution remain limitations.

## 19. References and verification notes

Official API/framework references consulted for the design surface:

- [ASP.NET Core 10 `JwtBearerOptions` API](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.jwtbearer.jwtbeareroptions?view=aspnetcore-10.0) — package API and options including metadata, claim mapping, token storage, error details, HTTPS metadata, and key-not-found refresh.
- [Configure JWT bearer authentication in ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) — standard `AddJwtBearer`, issuer/audience/signature validation, claims mapping, endpoint authorization, and test guidance.
- [IdentityModel `TokenValidationParameters` API](https://learn.microsoft.com/en-us/dotnet/api/microsoft.identitymodel.tokens.tokenvalidationparameters?view=msal-web-dotnet-latest) — algorithm allowlisting, lifetime/issuer/audience/signature controls, audience comparison, and logging-related properties.
- [IdentityModel `ConfigurationManager<T>` API](https://learn.microsoft.com/en-us/dotnet/api/microsoft.identitymodel.protocols.configurationmanager-1?view=msal-web-dotnet-latest) — metadata refresh, caching, and last-known-good configuration controls.

Official NuGet metadata and the successful restore confirm JwtBearer 10.0.15 and IdentityModel 8.19.2. The full API Release build passed with 0 warnings/errors, and 43 API tests passed. No deployment provider behavior, effective JwtBearer options, OIDC metadata behavior, or production authentication was verified.

## Current implementation outcome (2026-12-04; supersedes earlier status classifications)

The assessment above records the pre-implementation state. Since then, bounded Milestone 1C work has resolved Gate B and implemented the standard single-issuer adapter:

- Gate A remains complete. Loopback binding is unconditional even with complete OIDC settings.
- Gate B is complete. Standard JwtBearer validation is followed by a narrow original-payload integrity check that rejects conflicting duplicate configured subject/tenant claims, including escaped property names, before application identity construction. Standard IdentityModel still owns signature, issuer, audience, algorithm, expiration, and time validation; this check does not validate JWT signatures or trust unvalidated data.
- `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 resolves to IdentityModel 8.19.2. Exact issuer/audience, RS256, required expiration/not-before, 60-second skew, immutable startup config, exact permission mapping, explicit fallback policy, public liveness-only health, and protected agent route are implemented and tested.
- An explicit `RejectAll` scheme remains the default without OIDC settings. Partial or invalid OIDC configuration fails startup. Discovery metadata issuer is checked exactly, and the backchannel refuses non-HTTPS/off-origin requests before network send and disables redirects.
- A local HTTPS discovery/JWKS fixture verifies normal validation, claim spoofing resistance, user/tenant/resource authorization, metadata failure/issuer mismatch, exact audience, algorithms/lifetime, permission allowlisting, logging, key rotation, and old-key rejection after a fresh instance obtains updated metadata.
- A known removed key remains accepted in an already-running instance while its cached configuration still contains that key. The configured automatic refresh interval is 12 hours and refresh throttling is 5 minutes; no emergency SLA is claimed. Emergency operations must isolate and independently test each active instance for old-key rejection and replacement-key acceptance.
- No real issuer, deployment audience, claim names, permission values, or provider behavior is supplied/configured. The in-memory owner store, public liveness route, loopback-only listener, absent proxy support, and disabled tool/MCP execution remain limits. This is not production-ready.

Final verification: both project restores were up to date; API Release build passed with 0 warnings and 0 errors; full API suite passed 109 tests (0 failed, 0 skipped); focused OIDC integration suite passed 53 tests (0 failed, 0 skipped), including a synthetic 5-minute token lifetime assertion. Actual provider-issued token lifetime remains unverified because no provider is configured. `git diff --check` is recorded in the completion report after final diff inspection.
