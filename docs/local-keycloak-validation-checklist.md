# Local Keycloak and OIDC Validation Checklist

Use this checklist for a fresh local run. A checked automated test is not equivalent to a live browser/provider check. Record date, commit, environment, and safe outcomes (status codes/error references only); never record credentials, access/refresh tokens, authorization codes, cookies, or private keys.

Legend: **PASS (reported)** means a prior test report exists and should be rerun; **PENDING** means no current-run evidence is available; **N/A** means outside this milestone.

## Current status at v0.1.0 (2026-12-05)

The v0.1.0 release includes local Keycloak/OIDC login and authorization. User-confirmed browser screenshots show `local-user` with `/api/user` **200**, `/api/admin` **403**, and a permitted mock-agent request; `local-admin` has `/api/user` **200**, `/api/admin` **200**, and a permitted mock-agent request. These screenshots did not verify logout.

Automated frontend logout tests passed for application-local state clearing, no protected fetch without a session, signed-out state after remount, and the ability to initiate sign-in again. API tests verify missing authentication is rejected. This does **not** verify that Keycloak's identity-provider session was ended. Live browser logout, post-logout behavior, and fresh sign-in again for both accounts remain **PENDING**. A previously issued self-contained JWT may remain valid until expiry; short-lived tokens do not provide immediate revocation, and immediate individual-token revocation is deferred.

### Manual live logout verification (pending)

For each account (`local-user`, then `local-admin`), use the existing local Keycloak, API, and Vite environment. Do not capture credentials or token contents.

1. Open `http://127.0.0.1:5173`, sign in as the account, and verify API connected.
2. Verify `/api/user` is allowed for both; verify `/api/admin` is denied for `local-user` and allowed for `local-admin`; submit a permitted mock-agent request.
3. Select the application's **Sign out** action. Confirm the app returns to its unauthenticated state.
4. Refresh `http://127.0.0.1:5173`; confirm the app remains signed out and does not silently restore the prior session.
5. In the same browser profile, open `https://localhost:8443/realms/agent-platform/account`. A redirect to Keycloak sign-in indicates the browser no longer has an authenticated account session; if the account page remains authenticated, record that the provider session survived logout.
6. Back at the app, attempt a protected operation while signed out and confirm the UI requires sign-in. For a direct unauthenticated API check, open `http://127.0.0.1:5081/api/user` without supplying credentials; expect **401**. Do not copy, inspect, or reuse a prior token.
7. Sign in again as the same account and repeat the permission checks in step 2. Record only pass/fail and HTTP status, never credentials/tokens.

These checks are distinct from automated unit/integration coverage. Application-local logout clears the frontend session; the API is stateless and does not promise immediate rejection of a separately retained, unexpired JWT.

## 1. Repository and safety

- [ ] Confirm you are in the actual repository and on the intended feature branch.
- [ ] Preserve all pre-existing modified/untracked files.
- [ ] Confirm `.env`, `web/.env.local`, and generated certs are not being added to source control.
- [ ] Confirm API is configured for loopback only and local Keycloak binds `127.0.0.1`.
- [ ] Confirm no tool/MCP execution route is enabled.

## 2. Infrastructure health — PASS (user-confirmed)

From repository root, PowerShell:

```powershell
docker compose up -d --wait
docker compose ps
```

- [x] Keycloak Docker health check reports healthy (**user-confirmed**).
- [ ] Compose is using the intended pinned image (default `quay.io/keycloak/keycloak:26.8.2`).
- [ ] Keycloak host port is loopback-only; do not expose it to a LAN/public interface.
- [ ] Inspect `docker compose logs --tail 100 keycloak` only for safe startup errors; do not share secrets.

Health is recorded from the user's confirmation; it was not re-run during this documentation update.

## 3. TLS and OIDC discovery — discovery PASS (user-confirmed)

- [ ] Run `./scripts/Setup-KeycloakTls.ps1`; verify trusted `mkcert` CA and generated local certs.
- [ ] Do not bypass browser/.NET certificate validation.
- [x] OIDC discovery at `https://localhost:8443/realms/agent-platform/.well-known/openid-configuration` succeeded (**user-confirmed**).
- [ ] Compare the metadata issuer exactly with API/frontend configuration (discovery success was confirmed; exact comparison is pending).
- [ ] Confirm frontend authority, API issuer, and metadata issuer match exactly.
- [ ] Confirm client requests `openid profile email`, those client scopes exist, and no invalid-scope callback occurs.
- [ ] Confirm client redirect URI/origin exactly match `http://127.0.0.1:5173/auth/callback` and `http://127.0.0.1:5173`.

Do not capture or paste callback query parameters if they contain authorization codes or state.

## 4. Provisioning safety — Pester PASS and live provisioning PASS (user-confirmed)

- [x] Earlier Pester regression run covered missing attributes property, empty attributes, unrelated attributes, exact permission replacement, tenant mismatch, required actions, and password assignment policy: **10 passed, 0 failed, 0 skipped (user-confirmed)**. Later suite result: **12/12**, recorded in §10 and §12.
- [ ] Check Pester is installed, then run `scripts/tests/KeycloakDemoUserProvisioning.Tests.ps1`.
- [ ] If execution policy blocks the test, use a process-scoped PowerShell bypass only; do not change machine/user policy.
- [ ] Confirm test uses mocks and does not connect to live Keycloak.
- [x] `./scripts/Initialize-KeycloakUsers.ps1` completed successfully against live local Keycloak (**user-confirmed**).
- [x] `local-user` and `local-admin` profiles were updated and their explicit application permissions synchronized (**user-confirmed**).
- [x] Provisioning ran without `-ResetPasswords`; existing passwords were preserved (**user-confirmed**).
- [ ] If creating new accounts, complete the secure interactive initial temporary password prompt.
- [ ] Verify existing permanent passwords remain usable after a normal no-reset provisioning rerun; do this only through an authorized local login, never by printing/storing passwords.
- [ ] Verify tenant mismatch is rejected and unrelated attributes remain unchanged.
- [ ] Verify exact app permissions: `local-user` = `agent:user`, `agent:respond`; `local-admin` = `agent:user`, `agent:admin`, `agent:respond`.
- [ ] Verify role assignment does not substitute for the explicit permission claim.

The **10/10** Pester tests used mocked REST and did not themselves connect to Keycloak. The successful live provisioning is a separate user-confirmed check. It does not prove either existing password was used in a successful browser login.

## 5. API and frontend startup — automated build/test PASS (reported); local browser outcomes user-confirmed in §6

API terminal, repository root:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project src/AgentPlatform.Api/AgentPlatform.Api.csproj -- --urls http://127.0.0.1:5080
```

Frontend terminal, repository root:

```powershell
Copy-Item web/.env.example web/.env.local
Set-Location web
npm install
npm run dev
```

- [ ] Confirm API starts successfully with local OIDC settings and loopback URL.
- [ ] Confirm `GET http://127.0.0.1:5080/api/health` returns 200 without a token.
- [ ] Confirm Vite frontend at `http://127.0.0.1:5173` and `/api` proxy reaches API.
- [ ] Confirm missing token is not fabricated; protected calls require current in-memory access token.
- [ ] Confirm no token appears in browser storage, logs, copied diagnostics, or console output.

### Health and fallback authorization regression

- [x] `GET /health` returns **200** without a token (covered by API integration test after the fix).
- [x] `GET /api/health` remains anonymous and returns **200** without a token.
- [x] `GET /api/user` returns **401** without a token.
- [x] An authenticated identity without `agent:user` receives **403** from `/api/user`.
- [x] Admin and agent permission regression tests remain in the full API suite.

Historical verification 2026-12-05: the API suite passed **126/126** at that checkpoint. This was superseded by the later **129/129** run recorded in §10 and §12. The Release build succeeded with **0 warnings and 0 errors**. Automated integration tests are not a substitute for the separate live browser/API authentication checks below.

## 6. Browser authentication and permissions — VERIFIED (user-confirmed screenshots, 2026-12-05)

- [x] Live `agent-platform-web` has `agent-platform-subject` attached as a default scope with one Subject (`sub`) mapper (**read-after-write verified**). No user/credential/role/permission data was changed.

Obtain a fresh login token after this update before checking the protected API. Updating the realm import alone does not change an existing persistent realm. Keep live claim inspection limited to claim names, presence, counts, and outcomes; never print or save the token.

Using the real local demo accounts, without recording credentials or tokens:

- [x] `local-user`: dashboard/login and API-connected indicator succeeded; `/api/user` returned **200**; `/api/admin` returned **403** as expected; permitted mock-agent request succeeded (**user-confirmed from browser screenshots**).
- [x] `local-admin`: dashboard/login and API-connected indicator succeeded; `/api/user` and `/api/admin` returned **200**; permitted mock-agent request succeeded (**user-confirmed from browser screenshots**).
- [x] Automated frontend tests for both demo-account identities confirm local session clearing, no follow-up protected fetch without authentication, signed-out state after remount, and initiation of a new sign-in redirect. The API suite verifies unauthenticated protected calls return **401**. These are automated checks, not browser logout evidence.
- [ ] Live browser logout through Keycloak, post-logout rejection, and fresh login again for both accounts remain pending.
- [ ] Replaying a previously issued self-contained access token after logout is not revoked immediately; it may remain valid until expiration. Immediate individual-token revocation is deferred by ADR-0010.
- [ ] Confirm expired/missing in-memory session leads to sign-in recovery guidance.
- [ ] Confirm denied access produces actionable 403 guidance and a safe diagnostic reference.
- [ ] Confirm validation error displays field-level guidance where applicable.

The earlier HAR showed protected API calls without an Authorization header and 401 responses. Later fresh browser screenshots confirm the local login and protected user/admin/mock-agent outcomes above. These results are user-confirmed, not independently captured in this session. They verify local Keycloak/OIDC authentication and authorization only; they do not establish production identity-provider or deployment readiness.

## 7. Automated regression verification — PASS (reported; rerun)

From repository root:

```powershell
dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
Push-Location web
npm test -- --run
npm run build
Pop-Location
```

- [x] .NET Release build: 0 warnings, 0 errors (**reported**).
- [x] API tests: latest recorded run **129 passed, 0 failed, 0 skipped** (**2026-12-05**, synthetic token/metadata tests; no real Keycloak tokens).
- [x] Frontend tests: latest recorded run **17 passed** (**reported**).
- [x] Frontend production build succeeded (**reported**).
- [x] Keycloak provisioning Pester tests: latest recorded run **12 passed, 0 failed, 0 skipped** (**reported**, mocked API).
- [x] `git diff --check`: exit 0 (**reported**; line-ending warnings were present).
- [x] Reran API Release tests/build for the current claim-integrity fix. Frontend and Pester suites were not rerun because no frontend or provisioning code changed in this task.

## 8. Milestone 1C acceptance and boundaries

- [x] Fresh local Keycloak login reached protected API operations successfully for both accounts (**user-confirmed screenshots**); automated token-validation tests separately cover configured validation rules.
- [x] Demonstrate local explicit permission outcomes: user gets user access/admin denial; admin gets user/admin access; permitted mock-agent requests succeed (**user-confirmed screenshots**).
- [ ] Demonstrate diagnostic reference and correlation on both API failure and frontend network failure.
- [x] Account provisioning and password preservation in the existing realm are recorded as user-confirmed in §4; `-ResetPasswords` was not used.
- [ ] Verify live Keycloak logout, post-logout behavior, and fresh sign-in again for both accounts through the browser. Automated application-local logout behavior is verified, but provider-session termination is not.
- [ ] Keep loopback binding enforced; no reverse proxy/forwarded-header support.
- [ ] Keep one issuer/audience per deployment; no production identity integration implied.
- [ ] Keep tool/MCP execution disabled.
- [ ] Do not describe the sample as production-ready.

## 9. Safe shutdown

- [ ] Stop only API/frontend processes with Ctrl+C.
- [ ] Stop Keycloak while preserving realm/users with `docker compose down`.
- [ ] Do not use `docker compose down -v` as routine cleanup: it deletes the named Keycloak database volume and realm data.

## 10. Automated and infrastructure verification record (2026-12-05)

- [x] API claim-integrity/security regression suite — latest recorded **129/129 passed**; synthetic tokens/test metadata, not live tokens.
- [x] API Release build — **0 warnings, 0 errors**.
- [x] Earlier frontend run — **14/14 passed**; production build succeeded. The later recorded suite has **17 passed** (see §7).
- [x] Provisioning Pester suite — latest recorded **12/12 passed**, process-scoped policy bypass only.
- [x] Live OIDC discovery succeeded with TLS validation; live `agent-platform-subject` scope association was read-after-write verified.
- [x] Rebuilt API smoke checks on loopback port 5081: `/health` and `/api/health` 200 anonymously; `/api/user` and `/api/admin` 401 without credentials.
- [x] Frontend root and Vite `/api/health` proxy returned 200; the user separately confirmed the API-connected indicator in browser screenshots.
- [x] Fresh authenticated browser/API results for both accounts and mock-agent authorization are user-confirmed in §6.
- [ ] Live Keycloak browser logout and post-logout checks remain pending; automated local session behavior is covered in §6.
- [ ] Independently verify Keycloak container health in this shell; Docker CLI was unavailable. Prior user-confirmed health result remains documented.

No live account or password changes were made during those checks. No token was decoded, logged, or persisted. The later user-confirmed fresh authorization flows in §6 supersede the earlier note that a new flow was still required after the subject-scope change.

## 11. Browser verification handoff — API on port 5081

The Vite proxy target is configurable through `VITE_API_PROXY_TARGET`. The committed example defaults to `http://127.0.0.1:5080`; this local checkout's ignored `web/.env.local` override points to `http://127.0.0.1:5081`. Vite was started from `web`, and `http://127.0.0.1:5173/api/health` returned **200** on 2026-12-05. The backend `/health` and `/api/health` routes on 5081 also returned **200**. Do not stop the existing API process on port 5080.

The initial 5081 launch reported `KeycloakLocal` but used the repository root as the content root. Since `appsettings.KeycloakLocal.json` is in `src/AgentPlatform.Api`, it was not loaded and the API correctly fell back to `RejectAll`. Only the API process previously started for port 5081 was restarted; port 5080 was not touched. The corrected startup uses the API project directory as the working/content root:

```powershell
Push-Location .\src\AgentPlatform.Api
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet .\bin\Release\net10.0\AgentPlatform.Api.dll --urls http://127.0.0.1:5081
Pop-Location
```

Verified on 2026-12-05: startup log reports **OIDC-JWT**, environment `KeycloakLocal`, and content root `src/AgentPlatform.Api`. `/health` and `/api/health` return **200**, unauthenticated `/api/user` returns **401**, and `/api/health` through Vite at `http://127.0.0.1:5173/api/health` returns **200**. The API remains bound to loopback. Vite uses the ignored local `web/.env.local` proxy override for port 5081.

User-confirmed fresh browser checks:

1. `local-user`: dashboard/login and API connected; `/api/user` 200; `/api/admin` 403; permitted mock-agent request succeeded.
2. `local-admin`: dashboard/login and API connected; `/api/user` 200; `/api/admin` 200; permitted mock-agent request succeeded.

These are user-confirmed screenshot results. Automated tests now cover local session clearing and unauthenticated follow-up behavior; real Keycloak browser logout and re-login remain pending. Replaying an already-issued self-contained JWT is not immediately revoked under the accepted policy. Do not capture credentials or token contents.

## 12. local-admin authorization correction — live configuration fixed

- [x] Confirmed the API mapper/policies use `app_permissions` as the exact external claim and `agent_platform_permission` as the application claim; only explicitly allowlisted permission values grant access.
- [x] Confirmed live `agent-platform-api` scope is attached and its user-attribute mapper emits multivalued `app_permissions` in access tokens.
- [x] Root cause confirmed: Keycloak User Profile did not define `tenant_id` or `app_permissions`; both live accounts therefore had neither attribute, and the default unmanaged-attribute policy ignored the attempted values.
- [x] Added both as managed attributes with administrator-only view/edit; `app_permissions` is multivalued. Existing profile configuration was preserved.
- [x] Re-synchronized existing `local-user` and `local-admin` accounts without `-ResetPasswords`; read-after-write verified `tenant_id=local`, user permissions `agent:user,agent:respond`, and admin permissions `agent:user,agent:admin,agent:respond`.
- [x] Added structured 403 logs containing diagnostic reference, status, error code, and operation without credentials or identity values. The historical `AP-CE0673CCA01F4759` was not present in the captured logs and cannot be correlated retrospectively.
- [x] API Release test suite: **129 passed, 0 failed, 0 skipped**; Release build: **0 warnings, 0 errors**.
- [x] Keycloak provisioning Pester suite: **12 passed, 0 failed** (process-scoped execution-policy bypass; mocked REST).
- [x] After restart, the 5081 API reports `OIDC-JWT` in `KeycloakLocal`; `/api/health` returns 200, unauthenticated `/api/user` returns 401, and Vite `/api/health` returns 200.
- [x] Fresh browser login and live protected API checks for both accounts and mock-agent requests — user-confirmed in §6.
- [ ] Live Keycloak browser logout and post-logout protected-operation checks remain pending; automated local session behavior is covered in §6.

## 13. Hybrid workspace and latest local verification (2026-12-05)

### Automated checks completed in this run

- [x] API Release test suite (`dotnet test --configuration Release --no-restore`): **142 passed, 0 failed, 0 skipped**. Includes synthetic HTTP coverage for owner-scoped conversation creation/tool history, admin-only same-tenant approval queue, requester-only approval status, pre-approval conflict, same-tenant different-admin approval, and single-use replay rejection.
- [x] API Release build (`dotnet build --configuration Release --no-restore`): **0 warnings, 0 errors**. (`--no-restore` used; no fresh NuGet restore claim is implied.)
- [x] Frontend tests (`npm.cmd test -- --run`): **21 passed across 4 files**, including workspace-shell smoke coverage.
- [x] Frontend production build (`npm.cmd run build`): succeeded.
- [x] Keycloak provisioning Pester 3.4.0 tests (run on host with process-scoped execution policy bypass; mocked REST): **12 passed, 0 failed, 0 skipped**.
- [ ] Live Keycloak browser login, request, approval, GenUI, logout, and post-restart history remain **PENDING**. Browser automation (`chrome_devtools` MCP) could not connect because Chrome remote debugging (`DevToolsActivePort`) was unavailable.

### Current local services and TLS recheck

- [x] Docker CLI is available; `agent-platform-core-keycloak-1` (`quay.io/keycloak/keycloak:26.8.2`) is running and healthy on `127.0.0.1:8443`, serving the local revocation-capable certificate (`server-revocation.fullchain.pem`) issued by `Agent Platform Local Development CA` (installed in `CurrentUser\Root`, backup preserved under `%LOCALAPPDATA%\AgentPlatformCore\backups\keycloak-tls-20261205-195506\`).
- [x] Local CRL server on `127.0.0.1:8765` returned HTTP 200 (`605` bytes; `Next Update: Dec 12 14:27:22 2026 GMT`, no revoked certs).
- [x] Strict TLS + online revocation checks succeeded from Windows host: `X509Chain` (`RevocationMode=Online`) built `True`, `.NET HttpClient` (`CheckCertificateRevocationList=$true`) fetched OIDC discovery, `curl.exe -vI` returned `HTTP/1.1 200 OK` without insecure/no-revoke flags, and `Invoke-RestMethod` confirmed `issuer=https://localhost:8443/realms/agent-platform` and JWKS (`2` keys).
- [x] Replaced the stale `19:46:33` API process on port `5081` with the rebuilt Release API (`ASPNETCORE_ENVIRONMENT=KeycloakLocal`, `OIDC-JWT` profile, content root `src/AgentPlatform.Api`). Port `5080` had no listener and was untouched.
- [x] Live HTTP checks on the restarted `5081` API and Vite (`5173`): `GET /health`, `GET /api/health`, `GET http://127.0.0.1:5173/`, and `GET http://127.0.0.1:5173/api/health` all returned **200**; unauthenticated `GET /api/user`, `GET /api/admin`, `GET /api/conversations`, `POST /api/conversations`, `GET /api/mcp/approvals`, `POST /api/agent/responses`, `POST /api/tools/invoke`, `POST /api/mcp`, and `POST /api/mcp/approvals` all returned **401**; CORS allowed `http://127.0.0.1:5173` and denied `http://evil.example`.

### UI and workflow implementation status

- [x] Added a single React shell with Workspace, Tools, Approvals, History and API-verified Admin Console navigation. No new frontend package was added.
- [x] Workspace uses existing OIDC and protected API clients; it connects the mock-agent response, protected synthetic catalog search and allowlisted catalog-results renderer. Mock responses and synthetic data are labelled.
- [x] Tools view reads the real `tools/list` registry metadata. Discovery does not grant permission.
- [x] API now exposes a same-tenant `agent:admin` pending-approval queue, requester/tenant-scoped request status and protected conversation creation. Approved execution is shown only after the requester reads `approved`; pending/expired/consumed execution conflicts, identity/tenant mismatch remains forbidden, and replay is rejected.
- [x] Conversation-associated read-only tool outcomes are stored in the existing bounded JSON conversation document and returned only through owner/tenant-scoped history.
- [ ] The old diagnostic log for `AP-0354B0F8AB5C4DE5` records only `POST /api/mcp`; it does not preserve caller or approval state. Current source and regression tests demonstrate the premature-call path: the former UI enabled a call immediately after creating a pending approval and the API correctly denied it. The exact historical approval state cannot be reconstructed from the safe log.
- [ ] Separate live `local-user` and `local-admin` browser sessions, actual admin approval, browser GenUI rendering, live logout, and history retrieval after restarting the 5081 API remain **PENDING**. Do not treat synthetic API tests or store recreation tests as live browser/process-restart evidence.

### Manual browser verification steps (to complete M6)

1. Confirm Keycloak (`8443`), CRL server (`8765`), updated API (`5081`), and Vite (`5173`) remain running.
2. Open `http://127.0.0.1:5173` in Chrome and verify `API connected`.
3. Sign in as `local-user`:
   - In **Tools**, verify `catalog.search` metadata loads from `tools/list`.
   - In **Workspace**, send a mock-agent message and run **Run read-only search**; verify the allowlisted `catalog-results` GenUI card renders and the conversation appears in **History**.
   - Click **Request admin approval**, copy/note the Approval ID (shown as `pending`), and verify **Execute once** is not yet enabled.
   - Sign out as `local-user` and confirm the app returns to the signed-out view (optionally verify `https://localhost:8443/realms/agent-platform/account` prompts for sign-in).
4. Sign in as `local-admin` (or a separate browser profile):
   - Verify **Admin console** appears in navigation; probe `/api/user` (**200**) and `/api/admin` (**200**).
   - Open **Approvals**, locate `local-user`'s pending request, and click **Approve as separate administrator**.
   - Sign out as `local-admin`.
5. Sign back in as `local-user`:
   - Check the approval status (now `approved`), click **Execute approved call once**, and verify `catalog-results` GenUI renders and a second click / replay is rejected (`409 Conflict`).
   - Open **History** and confirm the conversation and tool execution record appear.
6. Restart only the API process on port `5081`, refresh/re-authenticate in the browser as `local-user`, open **History**, and confirm the saved conversation and tool execution history reopen cleanly.
