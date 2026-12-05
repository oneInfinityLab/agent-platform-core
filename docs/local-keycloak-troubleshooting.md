# Local Keycloak and OIDC Troubleshooting

Use this guide with the [implementation guide](local-keycloak-oidc-implementation-guide.md), [development setup](development/setup.md), [ADR-0010](decisions/0010-replaceable-oidc-authentication.md), and [security baseline](security/security-baseline.md). Do not paste credentials, cookies, authorization codes, tokens, private keys, or unredacted HAR files into logs or issues. Never disable TLS validation as a workaround.

## API returns `TOKEN_CLAIM_INTEGRITY_FAILED` after Keycloak login

**Observed symptom:** Keycloak login succeeds and health is public, but a protected API request returns 401 with `TOKEN_CLAIM_INTEGRITY_FAILED` / `Token claim integrity check failed.`

**Code path:** after JwtBearer validates signature, issuer, audience, algorithm, and lifetime, `OnTokenValidated` calls `JwtPayloadClaimIntegrity.IsValid`. It rejects a non-`JsonWebToken`, missing encoded payload, absent/invalid configured subject, a non-string/empty singular claim, or conflicting duplicate top-level `sub` / `tenant_id`. This check runs before `OidcPrincipalMapper`; permission values and role expansion do not produce this failure code.

**Confirmed live configuration mismatch:** read-only inspection of the live `agent-platform-web` client found default scopes `agent-platform-api`, `profile`, and `email`; no direct subject mapper and no `basic` scope were present. The `agent-platform-api` scope correctly mapped `tenant_id` and `app_permissions` as access-token claims and included the API audience. The API config mapped `sub`, `tenant_id`, and `app_permissions` as expected. Keycloak 25+ moved access-token `sub` emission into a Subject (`oidc-sub-mapper`) client-scope mapper, so the inspected live client lacked the configuration that supplies required `sub` ([Keycloak upgrade notes](https://github.com/keycloak/keycloak/blob/main/docs/documentation/upgrading/topics/changes/changes-25_0_0.adoc#sub-claim-is-added-to-access-token-via-protocol-mapper)).

The API also had an overstrict `ValidFrom == DateTime.MinValue` precheck, making absence of `nbf` fail claim integrity. [RFC 7519 section 4.1.5](https://www.rfc-editor.org/rfc/rfc7519.html#section-4.1.5) makes `nbf` optional; Keycloak upgrade notes also state `nbf` may be omitted ([Keycloak upgrade notes](https://github.com/keycloak/keycloak/blob/main/docs/documentation/upgrading/topics/changes/changes-25_0_0.adoc#removing-deprecated-methods-from-accesstoken-idtoken-and-jsontoken-classes)). The live JWT was not decoded or logged, so its claim values were never exposed. The live configuration and code path establish both compatibility defects; the generic failure event itself does not distinguish which one was encountered first.

**Fix:** the realm import now defines and assigns an explicit `agent-platform-subject` scope with Keycloak's `oidc-sub-mapper` to the API client. The integrity check still requires a non-empty subject and rejects conflicting duplicate subject/tenant claims. JwtBearer still requires and validates expiration, and still validates `nbf` whenever it is present; only the invalid requirement that `nbf` must always exist was removed. Issuer, audience, RS256/signature, tenant, and permission checks remain strict. No roles are expanded into permissions.

**Live Keycloak configuration:** it needed the subject scope attached to the existing `agent-platform-web` client. A targeted non-destructive Admin API update created `agent-platform-subject` with one `oidc-sub-mapper`, attached it as a default client scope, and verified the association. No user, password, role, or permission data was changed. The repository import now contains the same scope and association. A fresh login must issue a new token before live API success can be assessed.

**Verification at that point (2026-12-05):** API tests passed **126/126** and Release build succeeded with **0 warnings and 0 errors**. Tests cover a valid token with omitted optional `nbf`, future `nbf` rejection, required expiration, missing subject rejection, and conflicting duplicate subject/tenant rejection. The live client scope association was verified after update. Fresh browser/API results were pending then; they are now user-confirmed as recorded in the latest results section below.

**Files:** `JwtPayloadClaimIntegrity.cs`, `OidcJwtAuthenticationIntegrationTests.cs`, `keycloak/import/agent-platform-realm.json`, ADR-0010, and this guide.

## Health endpoint returns 401

**Observed symptom:** with the `KeycloakLocal` environment and OIDC-JWT authentication active, `GET /health` returned 401 and API logs included `DenyAnonymousAuthorizationRequirement: Requires an authenticated user.` `GET /api/user` returned 401 without a token as expected.

**Root cause:** the global fallback authorization policy correctly requires an authenticated user for endpoints without explicit authorization metadata. The API previously exposed `/api/health` as anonymous but had no `/health` route. A request to the root health path therefore did not reach a health endpoint explicitly marked anonymous.

**Fix:** map `/health` as an explicit liveness endpoint with ASP.NET Core `.AllowAnonymous()`. Preserve `.AllowAnonymous()` on the existing `/api/health` compatibility route. Keep the fallback policy and all `/api/*` endpoint policies unchanged.

**Verification (2026-12-05):** the full API suite passed **125/125** tests, and the Release API build succeeded with **0 warnings and 0 errors**. Integration tests assert both health paths return HTTP 200 without a token, `/api/user` returns 401 without a token and 403 for a valid identity lacking `agent:user`, and existing admin/agent permission behavior remains covered. These tests do not require live Keycloak and do not verify the separate browser-to-API flow.

**Files:** `src/AgentPlatform.Api/AgentPlatformApplication.cs`, `tests/AgentPlatform.Api.Tests/Security/OidcJwtAuthenticationIntegrationTests.cs`.

## 1. Compose readiness or health check does not pass

**Symptom:** `docker compose up -d --wait` waits or reports Keycloak unhealthy.

**Known configuration:** [compose.yaml](../compose.yaml) probes Keycloak's management listener on port 9000 at `/health/ready` from within the container. It publishes only the HTTPS application port 8443 on host loopback. This separation is intentional. The readiness probe uses a shell TCP connection and expects HTTP 200. The recorded conversation did not contain a verified live health-check failure trace or a confirmed root cause beyond checking that configuration; do not infer that the management endpoint is reachable from Windows at `https://localhost:9000`.

**Check:** in repository-root PowerShell run `docker compose ps` and `docker compose logs --tail 100 keycloak`. Inspect only non-secret startup/error lines. Check `.env` has the required local bootstrap values and generated certificate files exist. Do not print `.env`. Verify Docker Desktop is running and the pinned image can start. The user later reported Keycloak healthy; assistant execution reports were environment-dependent and previously lacked Docker.

**Fix/verification:** correct the actual Compose, certificate, image-pull, or startup error shown. Re-run `docker compose up -d --wait`, then `docker compose ps`. The user has now confirmed the local Keycloak Docker health check succeeded. A healthy container alone does not establish OIDC or API correctness.

**Files:** `compose.yaml`, `.env.example`, `scripts/Setup-KeycloakTls.ps1`.

## 2. Local HTTPS certificate warning or .NET metadata failure

**Symptoms:** browser certificate warning, discovery TLS failure, or API logs indicate OIDC metadata/JWKS could not be fetched.

**Cause/fix:** local Keycloak serves HTTPS using a `mkcert` certificate. The current user/browser and the API process must trust the generated CA. From repository root run `./scripts/Setup-KeycloakTls.ps1`; check that `mkcert` is available and generated files exist. If necessary restart the browser/process after CA installation. Do not disable certificate verification, install a permissive callback, or set `RequireHttpsMetadata=false`.

The recorded execution history includes a Windows PowerShell HTTPS client failure (`SEC_E_NO_CREDENTIALS`) in one environment. That does not establish a Keycloak server defect. Later the user reported discovery succeeded from Windows PowerShell. Verify from the same process context in which failure occurs.

**Verification:** open the discovery document in a browser or use a TLS-trusting PowerShell request. Confirm HTTP 200 and exact `issuer` equals `https://localhost:8443/realms/agent-platform`. Do not dump tokens or secrets. The user has confirmed OIDC discovery succeeded for the live local Keycloak instance. This does not establish that the browser callback or protected API calls pass end to end.

**Files:** `scripts/Setup-KeycloakTls.ps1`, `compose.yaml`, `web/.env.example`, `src/AgentPlatform.Api/appsettings.KeycloakLocal.json`.

## 3. OIDC discovery fails or issuer does not match

**Check:** compare discovery URL, metadata `issuer`, API `Authentication:Oidc:Issuer`, and frontend authority. Exact issuer validation is deliberate. The local authority is `https://localhost:8443/realms/agent-platform`; `localhost` and `127.0.0.1` are not interchangeable as OIDC issuer names. Keep the API's metadata HTTPS requirement enabled.

**Verification:** discovery responds HTTP 200, returns the expected issuer and usable authorization/token/JWKS endpoints. API tests exercise synthetic OIDC metadata/JWKS, not necessarily the live realm. A successful discovery request does not prove the frontend callback or API token validation.

## 4. `error=invalid_scope` on callback

**Observed root cause:** the imported realm referenced default client scopes `profile`, `email`, `roles`, and `web-origins` that were missing in the affected realm import. The frontend requested `openid profile email`; Keycloak rejected a requested scope when the referenced standard client scope was absent. The confirmed correction was to restore/attach the required standard `profile` and `email` client scopes and correct realm/client import configuration. Do not remove frontend scopes without checking claim use.

**Verification:** inspect the live client's default/optional client scopes and compare them with the frontend request. Retry sign-in and confirm authorization then token exchange completes and returns to `/auth/callback`. Earlier user-reported logs included the missing references; later login was reported successful. Do not claim a current live realm was re-imported or verified unless freshly checked.

**Files:** `keycloak/import/agent-platform-realm.json`, `web/src/auth/oidc.ts`.

## 5. Redirect URI or PKCE callback error

**Check:** the browser origin is exactly `http://127.0.0.1:5173`; the realm client's valid redirect URI includes `http://127.0.0.1:5173/auth/callback`, and web origin matches. `localhost` vs `127.0.0.1`, port, path, and trailing slash differences can break callbacks. Keep Authorization Code flow and PKCE S256. Do not enable implicit flow or weaken PKCE.

**Verification:** start Vite using `web/.env.example` copied to `web/.env.local`, confirm callback completion, then use the UI to check a protected API endpoint. The test suite exercises frontend logic but is not a real browser/provider callback test.

**Files:** `keycloak/import/agent-platform-realm.json`, `web/src/auth/oidc.ts`, `web/src/auth/AuthProvider.tsx`.

## 6. API returns 401 after login

**Possible causes:** missing Authorization header; expired/missing in-memory token; wrong API audience; issuer, signature, or time validation failure; missing/inconsistent subject, tenant, or permission claims; API started under the default RejectAll profile; API cannot retrieve trusted metadata/JWKS.

**History:** a user-provided HAR showed successful discovery and token exchange and an authenticated UI, but `GET /api/user`, `GET /api/admin`, and `POST /api/agent/responses` returned 401 without an Authorization request header. This strongly indicated frontend token propagation was missing. The frontend was changed to use a shared protected API client reading the current in-memory access token from the existing OIDC manager and attaching `Authorization: Bearer ...`; the public health request does not need the token. Automated tests were added. The historical root cause of any later 401 after the header is attached was not established from token inspection and must not be guessed.

**Check safely:** verify API is started with `$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"`; use the frontend API actions; inspect only whether request authentication is present in a local browser/network diagnostic, never copy or reveal the token. Confirm audience mapper `agent-platform-api`, configured audience, `sub`, `tenant_id`, and explicit `app_permissions`. Do not decode or log credentials to make authorization decisions. Restart the API after configuration/code changes.

The recorded API integration tests and build used synthetic tokens and test metadata. At the time of that report, a fresh real-Keycloak protected-call check was pending; later user-confirmed browser results are recorded in the latest results section below.

**Files:** `web/src/api/client.ts`, `web/src/auth/AuthProvider.tsx`, `web/src/auth/oidc.ts`, `keycloak/import/agent-platform-realm.json`, `src/AgentPlatform.Api/appsettings.KeycloakLocal.json`, API authentication/mapping sources.

## 7. Distinguish 401 from 403

- **401:** no authenticated principal or token rejected. Sign in again for absent/expired session; for issuer/audience/signature/metadata/claim integrity errors, check configuration and discovery. Do not fix a 401 by broadening permissions.
- **403:** authentication succeeded but the exact required application permission or resource scope is absent. Check the user's explicit `app_permissions` attribute and account tenant. Realm roles alone do not grant application permissions.

Expected local checks are also now user-confirmed from fresh browser screenshots: `local-user` has `/api/user` 200, `/api/admin` 403, and a successful permitted mock-agent response; `local-admin` has `/api/user` and `/api/admin` 200 and a successful permitted mock-agent response. This confirmation is separate from automated tests. Logout and post-logout rejection are still pending.

### Confirmed live `local-admin` 403 on `/api/user`

**Diagnostic reference:** `AP-CE0673CCA01F4759`. The existing API logs contained generic `Bearer forbidden` / request-finished 403 entries but did not include that reference, so the historical request cannot be matched to a specific log line. The API now emits a safe structured warning for 403 responses with the diagnostic reference, status, stable code, and method/path. It does not log credentials, token data, user identifiers, or claim values.

**Confirmed root cause:** the live `agent-platform-web` client had the `agent-platform-api` scope attached, and its `app_permissions` User Attribute mapper was correctly configured for access tokens and multivalued values. API settings and `OidcPrincipalMapper` also matched the exact `app_permissions` input claim and mapped only allowlisted values to `agent_platform_permission`, which the `AgentUser`/`AgentAdmin` policies require. However, both live users lacked `tenant_id` and `app_permissions`. The realm User Profile managed only `username`, `email`, `firstName`, and `lastName`; Keycloak ignored attributes not defined in that profile. The default unmanaged-attribute policy is disabled. See the [Keycloak user profile guide](https://www.keycloak.org/docs/26.8.1/server_admin/).

**Fix:** the provisioning module now idempotently adds `tenant_id` and multivalued `app_permissions` to the managed profile, restricts both attributes to administrator view/edit, preserves other profile settings, and then synchronizes the existing account attributes. The live profile and accounts were updated using `Initialize-KeycloakUsers.ps1` without `-ResetPasswords`. Read-after-write verified `local-user` has `agent:user, agent:respond` and `local-admin` has `agent:user, agent:admin, agent:respond`, both in tenant `local`. No password endpoint was called.

**Verification status:** fresh login and the user/admin/mock-agent outcomes for both accounts have since been confirmed by the user from browser screenshots. The corrected attributes require freshly issued tokens, and the reported fresh logins satisfy that condition. Logout and post-logout rejection have not been verified. No token contents were inspected for this documentation update.

## 8. Audience and permission mapping

The API audience is `agent-platform-api`. The realm client scope adds this audience and maps user attributes to `tenant_id` and `app_permissions`. Provisioning sets exact explicit permission strings. Do not infer permissions from realm roles, arbitrary groups, `scope`, or `scp`. If an authenticated user gets 403, check the configured claim names and exact permission allowlist, then re-run provisioning only after confirming the local tenant and account. Do not overwrite permanent passwords: the provisioning script preserves them unless explicitly invoked with `-ResetPasswords`.

**Files:** `keycloak/import/agent-platform-realm.json`, `scripts/KeycloakDemoUserProvisioning.psm1`, `src/AgentPlatform.Api/Security/OidcPrincipalMapper.cs`, `src/AgentPlatform.Api/appsettings.KeycloakLocal.json`.

## 9. Diagnostic references and correlation IDs

Unexpected API/frontend failures are designed to carry a non-sensitive diagnostic reference (API form `AP-` plus random hex), correlation ID, stable error code, status/operation, and safe technical details. The frontend sends `X-Correlation-ID`; API middleware echoes/records the correlation reference. Do not include tokens, headers, credentials, personal identity values, query secrets, or sensitive bodies when sharing diagnostics.

Earlier local requests returned a bodyless 401 without a correlation header while an old API process was running. The available evidence suggested that process had not been restarted with the current diagnostics code; that conclusion is limited to that observed process and is not evidence about later versions. Restart the API after changes, then retry. The frontend retains a generated reference if the API cannot be reached. When reporting a failure, share the reference, operation, timestamp, safe error code, and HTTP status only.

## 10. Frontend OIDC manager initialization and token storage

Event listeners must be registered only after the single `UserManager` is initialized; cleanup removes the handlers from that same manager and tolerates an uninitialized instance. The access token is held in the custom in-memory user store; redirect state alone uses `sessionStorage`. Missing/expired token clears session and asks the user to sign in; no fake credential is sent. Do not add a second manager, persist tokens, or log them. Automatic silent renew is disabled, so reload/expiry requires a fresh sign-in.

**Files:** `web/src/auth/AuthProvider.tsx`, `web/src/auth/oidc.ts`, `web/src/api/client.ts`.

## 11. StrictMode and optional `attributes` regression

**Symptom:** provisioning failed at `New-KeycloakDemoUserPayload` with `The property 'attributes' cannot be found on this object`.

**Confirmed cause:** under `Set-StrictMode -Version Latest`, Keycloak representations that omit optional properties cannot be read directly. The module now uses a narrow optional-property helper that checks dictionaries and PSObject properties before returning a value. It does not weaken StrictMode or suppress arbitrary errors. Attribute maps are copied first, then the approved tenant and exact `app_permissions` values are applied; unrelated attributes survive, and mismatched tenant ownership is rejected.

Regression cases cover absent attributes, empty attributes, unrelated attributes, exact permission replacement, tenant protection, required actions, and password-preservation policy. The latest StrictMode Pester run passed **10/10** tests using mocked REST calls; those tests did not connect to Keycloak.

**Verification:** latest reported Pester suite: 10 passed, 0 failed, 0 skipped. Pester 3.4.0 was run in a separate PowerShell process with a process-only execution policy bypass because direct invocation was blocked. No machine/user execution policy was modified. Subsequently, the user confirmed that `Initialize-KeycloakUsers.ps1` succeeded against live local Keycloak, updated both demo profiles, synchronized explicit permissions, and preserved existing passwords because `-ResetPasswords` was not used. No frontend or API code changed in that latest provisioning fix. Browser/API end-to-end checks remain pending.

**Files:** `scripts/KeycloakDemoUserProvisioning.psm1`, `scripts/tests/KeycloakDemoUserProvisioning.Tests.ps1`.

## 12. Remaining unresolved / unverified items

- Logout, in-memory session clearing, and post-logout rejection remain pending (see user-confirmed results below).
- A live first-login temporary-password-change flow is not confirmed. Provisioning preserved existing permanent passwords because `-ResetPasswords` was not used; that is separate from testing Keycloak's temporary-password UX.
- Fresh full local Compose/TLS/browser run in this execution environment; prior tool availability varied, while the user reported Keycloak healthy and discovery succeeding.
- Production identity provider, account status/revocation, reverse proxy, persistent ownership store, and external network binding are out of scope. No tool or MCP execution is enabled.

See the [validation checklist](local-keycloak-validation-checklist.md) for a current run sheet.

## Latest user-confirmed browser results (2026-12-05)

- `local-user`: dashboard/login and API connected; `/api/user` **200**; `/api/admin` **403** as expected; permitted mock-agent request succeeded.
- `local-admin`: dashboard/login and API connected; `/api/user` **200**; `/api/admin` **200**; permitted mock-agent request succeeded.

These results are user-confirmed from browser screenshots, not independently captured by this troubleshooting session. They verify the demonstrated local Keycloak/OIDC authentication and authorization flows only. Logout, in-memory session clearing, and rejection of protected calls after logout remain pending. Do not infer production OIDC, Entra ID, MCP, or production deployment readiness from these results.

## Historical fresh-login verification status (superseded 2026-12-05)

At the time of this earlier entry, the fresh login and protected API results were pending. The later user-confirmed screenshot results above supersede that status for login, `/api/user`, `/api/admin`, and mock-agent operations. The port/process and Docker availability notes describe that earlier environment and are not fresh checks. Logout remains pending. Do not reuse or expose token contents.
