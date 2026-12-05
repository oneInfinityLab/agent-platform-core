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

- [x] API Release test suite: **142 passed, 0 failed, 0 skipped**. Includes synthetic HTTP coverage for owner-scoped conversation creation/tool history, admin-only same-tenant approval queue, requester-only approval status, pre-approval conflict, same-tenant different-admin approval, and single-use replay rejection.
- [x] API Release build: **0 warnings, 0 errors**. Build/test outputs were directed to a separate directory because the running API process locked its existing Release DLL/apphost.
- [x] Frontend tests: **21 passed across 4 files**, including workspace-shell smoke coverage.
- [x] Frontend production build succeeded.
- [x] Keycloak provisioning Pester tests: **12 passed**.
- [ ] Live Keycloak browser login, request, approval, GenUI, and post-restart history were not run. The browser automation kernel could not initialize (`failed to write kernel assets: The system cannot find the path specified. (os error 3)`).

### Current local services and TLS recheck

- [x] `http://127.0.0.1:5173/` returned HTTP 200.
- [x] API `/api/health` at port 5081 returned HTTP 200; `/api/health` through Vite returned HTTP 200.
- [x] Keycloak TCP port 8443 was reachable.
- [ ] A fresh Windows PowerShell OIDC discovery request failed during TLS receive; `curl.exe` reported Schannel `SEC_E_NO_CREDENTIALS` and HTTP status 000. Docker CLI was unavailable, so container health/logs could not be independently checked from this shell. This latest result supersedes prior successful discovery evidence for current-state decisions.
- [ ] The API process on 5081 was deliberately left running and was not restarted. It holds its existing Release outputs open and does not include the additive API routes from this work. Do not use the new workspace approval/conversation surfaces against 5081 until the current Keycloak TLS backchannel issue is resolved and the API is restarted with the updated build.

### UI and workflow implementation status

- [x] Added a single React shell with Workspace, Tools, Approvals, History and API-verified Admin Console navigation. No new frontend package was added.
- [x] Workspace uses existing OIDC and protected API clients; it connects the mock-agent response, protected synthetic catalog search and allowlisted catalog-results renderer. Mock responses and synthetic data are labelled.
- [x] Tools view reads the real `tools/list` registry metadata. Discovery does not grant permission.
- [x] API now exposes a same-tenant `agent:admin` pending-approval queue, requester/tenant-scoped request status and protected conversation creation. Approved execution is shown only after the requester reads `approved`; pending/expired/consumed execution conflicts, identity/tenant mismatch remains forbidden, and replay is rejected.
- [x] Conversation-associated read-only tool outcomes are stored in the existing bounded JSON conversation document and returned only through owner/tenant-scoped history.
- [ ] The old diagnostic log for `AP-0354B0F8AB5C4DE5` records only `POST /api/mcp`; it does not preserve caller or approval state. Current source and regression tests demonstrate the premature-call path: the former UI enabled a call immediately after creating a pending approval and the API correctly denied it. The exact historical approval state cannot be reconstructed from the safe log.
- [ ] Separate live `local-user` and `local-admin` browser sessions, actual admin approval, browser GenUI rendering, and history retrieval after restarting the API remain pending. Do not treat synthetic API tests or store recreation tests as live browser/process-restart evidence.

### Safe continuation

1. Restore Keycloak TLS/OIDC discovery with chain and revocation validation enabled; do not alter certificates or trust stores without the required authorization and preservation steps.
2. Confirm the API profile is `OIDC-JWT`, build/restart only port 5081 from `src/AgentPlatform.Api` with `KeycloakLocal`, and recheck health plus anonymous `/api/user` 401.
3. In the browser, test user catalog search + GenUI; separately sign in as `local-admin` to approve; return to the original requester to execute once and inspect history.
4. Restart only the API and reopen the same conversation. Capture HTTP outcomes without credentials or token contents.
