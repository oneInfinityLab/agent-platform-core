# Local Keycloak and OIDC Implementation Guide

> Status snapshot (2026-12-05): local Keycloak/OIDC sign-in and protected API authorization for both demo accounts are user-confirmed from browser screenshots. This local integration is a demo/evaluation setup, not production identity configuration. Logout and post-logout rejection remain pending.

## Related decisions and source files

- [ADR-0010: Replaceable OIDC/JWT authentication architecture](decisions/0010-replaceable-oidc-authentication.md) is authoritative for authentication policy.
- [Development setup](development/setup.md) is the concise setup reference; this guide adds reproducible detail.
- [Security baseline](security/security-baseline.md) describes security boundaries and limitations.
- [Keycloak Compose configuration](../compose.yaml), [realm import](../keycloak/import/agent-platform-realm.json), [TLS setup script](../scripts/Setup-KeycloakTls.ps1), and [demo-user initializer](../scripts/Initialize-KeycloakUsers.ps1) are implementation sources.
- API settings: `../src/AgentPlatform.Api/appsettings.KeycloakLocal.json`; frontend OIDC settings: `../web/.env.example` and `../web/src/auth/oidc.ts`.

## Architecture and flow

Keycloak 26.8.2 is the local OpenID Connect identity provider. It is replaceable: the API consumes standard OIDC discovery and JWT Bearer validation and maps an explicitly configured issuer's claims into provider-neutral application identity and permissions. Application authorization does not depend on Keycloak role types. The local profile uses one issuer and audience, exact claim names, an explicit permission allowlist, RS256, signature/lifetime checks, and 60 seconds of clock skew. The default profile remains reject-all when OIDC configuration is absent. The API and Keycloak listeners are loopback-only.

The browser uses the React `oidc-client-ts` `UserManager`, Authorization Code + PKCE S256, and the public client `agent-platform-web`. It redirects to `/auth/callback`, stores redirect state in `sessionStorage`, and holds tokens in memory. The shared protected API client obtains the access token from that same manager and attaches it as a Bearer header. The Vite `/api` proxy forwards local API calls to `http://127.0.0.1:5080`. The API validates the token and maps the subject, tenant, and `app_permissions`; endpoints enforce permissions and resource scope before the mock model provider is called.

Local account records are synthetic. `local-user` has `agent:user` and `agent:respond`; `local-admin` has `agent:user`, `agent:admin`, and `agent:respond`. `PlatformUser` and `PlatformAdmin` are realm roles only; they do not automatically grant application permissions. Permission claims come from the explicit `app_permissions` user attribute mapper.

## Prerequisites

- Windows with PowerShell (the commands below use PowerShell syntax).
- Docker Desktop with Docker Compose available as `docker compose`.
- .NET 10 SDK.
- Node.js 20.19+ or 22.12+ and npm.
- `mkcert` on `PATH`; the TLS script installs its local CA into the current user's trust store.
- Browser and .NET process trust for the generated local development CA.

Never turn off TLS validation, use an insecure certificate callback, or set `RequireHttpsMetadata=false`. Do not commit `.env`, `web/.env.local`, generated certificates, credentials, tokens, or logs.

## Configure Keycloak HTTPS and Compose

Run these commands from the repository root in a PowerShell terminal. Create `.env` locally and set a unique local-only bootstrap password in your editor; do not paste it into a shared terminal transcript:

```powershell
Copy-Item .env.example .env
notepad .env
./scripts/Setup-KeycloakTls.ps1
docker compose up -d --wait
docker compose ps
```

The certificate script creates `keycloak/certs/server.crt.pem` and `server.key.pem` (ignored by Git) for `localhost` and `127.0.0.1`. Compose uses `quay.io/keycloak/keycloak:26.8.2` by default, Keycloak development mode, HTTPS, an imported realm, and a named `keycloak-data` volume. Host port 8443 is bound to `127.0.0.1`; the management readiness check runs inside the container against port 9000. A healthy Compose status is a useful infrastructure check, not proof that login, claims, or API authorization work.

Expected local addresses:

- Console: `https://localhost:8443/`
- Issuer: `https://localhost:8443/realms/agent-platform`
- Discovery: `https://localhost:8443/realms/agent-platform/.well-known/openid-configuration`
- Frontend: `http://127.0.0.1:5173`
- API: `http://127.0.0.1:5080`

The realm import configures `agent-platform-web`, exact local callback/origin values, standard `profile` and `email` scopes, the `agent-platform-api` audience mapper, `tenant_id`, and `app_permissions`. The frontend requests `openid profile email`. The API audience mapper is attached as a client scope; realm roles are not permission mappings.

## Provision demo accounts safely

From repository root, run:

```powershell
./scripts/Initialize-KeycloakUsers.ps1
```

The script reads local bootstrap settings from `.env`, calls the local Keycloak Admin API, and prompts for each initial password as a `SecureString`. It creates temporary initial credentials so the user changes the password at first login. It never prints passwords or tokens. On an existing account, rerunning without `-ResetPasswords` updates the approved profile/tenant/permission attributes and role assignment without resetting the permanent password. It preserves unrelated user attributes and existing unrelated required actions, refuses a tenant mismatch, and sets `app_permissions` to the account's exact allowlist. An explicit `-ResetPasswords` requests new temporary passwords; do not use that switch unless intentionally resetting both demo accounts.

Before synchronizing accounts, the script also ensures `tenant_id` and multivalued `app_permissions` are managed Keycloak User Profile attributes with administrator-only view/edit. This is necessary because Keycloak ignores attributes not defined in the managed user profile when unmanaged attributes are disabled. It preserves existing profile attributes and groups.

**Verified live result (reported by the user):** `Initialize-KeycloakUsers.ps1` completed successfully against the live local Keycloak instance. It updated the `local-user` and `local-admin` profiles and synchronized their explicit application permissions. It ran without `-ResetPasswords`, so existing passwords were preserved. The separate Pester suite uses mocked Admin API calls; it does not itself connect to Keycloak. The latest StrictMode regression run passed **10/10** tests.

## Start API and frontend

Use separate PowerShell terminals.

**Terminal 1 — API, from repository root:**

```powershell
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project src/AgentPlatform.Api/AgentPlatform.Api.csproj -- --urls http://127.0.0.1:5080
```

The environment selection loads `appsettings.KeycloakLocal.json`. It specifies the local issuer, `agent-platform-api` audience, claim names, allowlisted permissions, and frontend CORS origin. It contains no client secret. The normal/default profile remains reject-all. Do not bind to an external interface or place this sample behind a reverse proxy.

**Terminal 2 — frontend, from repository root:**

```powershell
Copy-Item web/.env.example web/.env.local
Set-Location web
npm install
npm run dev
```

Open `http://127.0.0.1:5173`. The SPA uses the configured discovery authority, public client ID, and callback route. There is no client secret. Tokens are not intentionally persisted in local/session storage; after a page reload or token expiry, sign in again. Automatic silent renewal is disabled.

## Login, logout, and API checks

1. Select **Sign in** and complete the Keycloak login and any first-login password change for the selected demo account.
2. The redirect returns to `/auth/callback`; the frontend completes the code exchange with PKCE and displays the authenticated user. Do not copy or print any token.
3. Use the frontend controls to call user/admin endpoints and the mock agent. Logout clears the in-memory OIDC session and redirects through the configured post-logout URI.
4. Expected results after a real successful login: `local-user`: `GET /api/user` → 200, `GET /api/admin` → 403, permitted `POST /api/agent/responses` → success. `local-admin`: user and admin endpoints → 200 and permitted mock-agent request → success.
5. `GET /api/health` is public and returns liveness only. Missing or invalid credentials should receive 401; an authenticated identity without the required permission should receive 403.

These are the expected outcomes. The user has since confirmed fresh browser screenshots showing successful login and the listed protected API/mock-agent outcomes for both accounts. This is user-confirmed live browser verification, separate from automated tests and earlier HAR evidence where API calls lacked an Authorization header. Logout and rejection after logout remain unverified. Earlier API integration tests use synthetic signed tokens and test metadata/JWKS, not Keycloak-issued tokens.

## Automated verification

Run from repository root; Pester's test module supports the repository's PowerShell test syntax:

```powershell
dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
Push-Location web
npm test -- --run
npm run build
Pop-Location
```

The recorded latest results in the available execution reports are API tests **125 passed**, frontend tests **14 passed**, and frontend production build **succeeded**. For the provisioning suite, Pester **3.4.0** was available; direct invocation was blocked by execution policy, then the suite ran in a child `powershell.exe` process with a process-scoped `-ExecutionPolicy Bypass`: **10 passed, 0 failed, 0 skipped**. Machine and user execution policies were not changed. Pester used mocked REST calls; the separate successful provisioning run was live. No frontend or API code changed in the latest provisioning fix. Re-run automated commands in the current checkout before treating historical counts as current results.

## Restart and cleanup

Stop only API and frontend processes with Ctrl+C. Stop Keycloak while retaining its data using:

```powershell
docker compose down
```

Restart with `docker compose up -d --wait`. The named volume persists realm and user data. `docker compose down -v` deletes the local Keycloak database and realm; it is destructive and is not routine cleanup. Do not delete it to troubleshoot login or provisioning.

## Boundaries

This is local development with synthetic accounts and in-memory resource ownership. It has no production identity-provider integration, production account lifecycle, immediate revocation of issued self-contained JWTs, reverse-proxy support, or persistent user/resource store. Health is intentionally public. Tool execution and MCP execution remain disabled. See ADR-0010 and the [security baseline](security/security-baseline.md) before changing these boundaries.

## Historical Milestone 1C verification snapshot (superseded 2026-12-05)

The API claim-integrity compatibility fix is implemented: the configured subject remains mandatory, while `nbf` is validated if present and is not required because JWT defines it as optional. Expiration remains required and lifetime validation remains enabled. The realm import and the existing live `agent-platform-web` client include the explicit `agent-platform-subject` default scope with a Subject mapper. The live scope association was verified after a targeted Admin API update. At the time of this earlier snapshot, a fresh login was required to receive a token with the mapper's `sub` claim; the later screenshot-confirmed fresh login is recorded below.

Automated results at that snapshot: API tests **126/126**; Release build **0 warnings and 0 errors**; frontend tests **14/14** and production build succeeded; mocked provisioning Pester **10/10**. The latest recorded API/Pester totals are 129 and 12 respectively, as reported below. The Pester run used a child PowerShell process with process-scoped execution-policy bypass; no machine/user policy was changed.

Safe HTTP probes at that snapshot: Keycloak OIDC discovery succeeded with normal TLS validation; `/health` and `/api/health` returned 200 anonymously; `/api/user` and `/api/admin` returned 401 without credentials on the rebuilt API. The frontend root and its `/api/health` proxy returned 200. Those probes alone did not prove authenticated API authorization or the visible frontend health indicator.

At the time of this earlier check, the API on 5080 was older than the rebuilt API on 5081 and fresh browser checks were pending. That status is superseded by the user-confirmed screenshot results below for login, API authorization, and mock-agent requests. Logout remains pending. The earlier API test suite used synthetic tokens; this distinction still applies.

## Latest user-confirmed browser acceptance (2026-12-05)

The user confirmed fresh login and browser screenshots for both local accounts:

- **local-user:** dashboard/login and API connected; `/api/user` returned **200**; `/api/admin` returned **403** as expected; permitted mock-agent request succeeded.
- **local-admin:** dashboard/login and API connected; `/api/user` and `/api/admin` returned **200**; permitted mock-agent request succeeded.

This verifies local Keycloak/OIDC authentication and authorization acceptance for these demonstrated operations. It is separate from automated test results. Logout, in-memory session clearing, and rejection of protected operations after logout have not been verified and remain pending. These results do not establish production OIDC, Entra ID, MCP, or production deployment readiness.

Latest recorded automated results: API tests **129 passed, 0 failed, 0 skipped**; API Release build **0 warnings, 0 errors**; frontend tests **14 passed** and production build succeeded; mocked Keycloak provisioning Pester suite **12 passed, 0 failed**. No suites were rerun for this documentation-only update.
