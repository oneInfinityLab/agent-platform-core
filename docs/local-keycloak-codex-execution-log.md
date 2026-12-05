# Local Keycloak and OIDC Codex Execution Log

This is a durable summary of the available task sequence, decisions, reported results, and remaining work. It is **not a verbatim transcript**. Long pasted attachment text was available only as bounded task content or a summary in the active context, so entries marked “reconstructed summary” should not be read as exact original prompts. No secrets, tokens, or user passwords are recorded.

## Repository context at documentation time

- Repository: `C:\Projects\2026\Presales Agent\agent-platform-core`
- Branch observed: `feature/milestone-1c-oidc-authentication`
- HEAD observed: `a1da80c docs: finalize proposed oidc authentication policy`
- Working tree: pre-existing modifications and numerous user-owned untracked files. No stage, commit, push, branch switch, reset, or cleanup was performed for this documentation task.
- The execution environment had a Git safe-directory ownership restriction; read-only inspection succeeded using a per-command safe-directory option. Do not change global Git configuration as part of this record.

## Work sequence and provenance

### 1. Architecture foundations and security milestones — reconstructed summary

Earlier instructions established a public provider-neutral Agent Platform Core, React/TypeScript/Vite frontend, .NET 10 API, Semantic Kernel behind an abstraction, MCP as a future integration boundary, custom schema-driven GenUI, no Azure-specific core dependency, and separate future OpenUI/Solutions Advisory repositories. Work remained on a feature branch, not `main` or `develop`; PR/merge actions were excluded.

Milestone 1A/1B tasks established trusted identity and authorization boundaries, deny-by-default policy, authoritative resource ownership lookup, loopback-only binding, no request-body identity trust, no tool/MCP execution, and security integration testing. These are historical context; current source/ADRs supersede any older chat phrasing.

### 2. Milestone 1C architecture — reconstructed summary plus repository evidence

The user requested a replaceable OIDC/JWT architecture, then reviewed ADR-0010 recommendations. The ADR now records standard ASP.NET Core JwtBearer with OIDC discovery, one issuer/audience per deployment for the initial milestone, exact validation, RS256, 60-second skew, explicit permission allowlisting, provider-neutral `(issuer, subject)` identity, and no automatic role/group-to-permission conversion. Multi-provider support and user access-status/revocation are future directions; immediate individual-token revocation is deferred. The ADR source now reports Accepted after later REV-008; acceptance is not production readiness. See [ADR-0010](decisions/0010-replaceable-oidc-authentication.md) and the [architecture review log](architecture/architecture-review-log.md).

Runtime remains loopback-only. The default profile rejects all tokens. Local Keycloak configuration is opt-in with `ASPNETCORE_ENVIRONMENT=KeycloakLocal`. Tool/MCP execution remains disabled.

### 3. Local Keycloak implementation assignment — reconstructed summary

The implementation request targeted local login and protected API evaluation rather than production readiness. It specified realm `agent-platform`, public client `agent-platform-web`, API audience `agent-platform-api`, Authorization Code + PKCE S256, trusted local HTTPS, explicit permission claims, and no weakening of ADR-0010 or security checks. Keycloak and its users/data were not to be destructively reset.

Repository implementation includes Compose with Keycloak 26.8.2, a localhost TLS generation script, realm import, local-only appsettings, frontend `.env.example`, and demo-user provisioning scripts. The user has now confirmed Keycloak Docker health and OIDC discovery. A fresh full browser/API run after later changes is still not evidenced in the available reports.

### 4. Frontend OIDC lifecycle TypeScript fix — actual task scope summary

The reported build errors said `oidcManager` could be null in event cleanup methods (`removeUserLoaded`, `removeUserUnloaded`, `removeAccessTokenExpired`). The request required the smallest safe fix: subscribe only after initialization, safely clean up the same manager, preserve login/logout/callback/PKCE, and run `npm.cmd run build`. The current implementation uses a shared OIDC manager and the later reported frontend production build succeeded. The precise original line-by-line Codex response is unavailable in the retained context.

### 5. Keycloak `invalid_scope` investigation — reconstructed from user report

The user observed callback `error=invalid_scope` and startup warnings that `profile`, `email`, `roles`, and `web-origins` references did not exist. The frontend requested `openid profile email`. The documented root cause was the imported realm's missing standard `profile` and `email` client scopes. Realm/client scope configuration was corrected to restore required scopes rather than silently removing frontend requests. Later the user reported successful login. The full Admin UI/API mutation transcript is unavailable; do not imply a fresh realm import or live re-verification.

### 6. Protected API Bearer token and diagnostics — actual task scope summary

The user supplied HAR evidence: discovery and token endpoint succeeded, frontend showed `local-user`, health returned 200, but protected API requests returned 401 with no Authorization header. The task requested a single shared authenticated API client using the existing in-memory OIDC manager, no token persistence/logging, health without auth, focused tests, API/frontend verification, and eventual real-browser confirmation. A wider requirement requested safe diagnostic references, structured correlation, user guidance, and developer-safe details.

Current source includes `web/src/api/client.ts`, auth/error UI and API diagnostic middleware, correlation/reference handling, and API/frontend tests. Historical report: frontend tests 14 passed, production build succeeded, API tests 125 passed. The tests are not proof of Keycloak-issued token behavior. The available report does not confirm a fresh real browser run showing `/api/user` 200, `/api/admin` 403, and agent success after this change. An earlier running API process returned a bare 401 without a correlation header; likely stale process was suspected, but this is not a confirmed root cause for the earlier bearer-less HAR or any later 401.

### 7. Demo-user onboarding and safe provisioning — reconstructed summary

The provisioning design created `local-user` and `local-admin` with synthetic tenant `local`, exact `app_permissions`, and separate realm roles. Provisioning uses secure prompts for initial temporary passwords, does not overwrite existing permanent passwords unless `-ResetPasswords` is explicitly passed, preserves unrelated attributes and actions, rejects tenant mismatch, and does not convert roles into application permissions. No secrets are included here. Live account profile state and a fresh password-change browser flow remain to be verified.

### 8. StrictMode optional `attributes` bug — exact failure summary

Reported error: `New-KeycloakDemoUserPayload : The property 'attributes' cannot be found on this object` at the payload builder. The fix added `Get-OptionalKeycloakProperty`, checking dictionary keys or PSObject properties while retaining `Set-StrictMode -Version Latest`. Existing attributes are copied before controlled `tenant_id` and `app_permissions` updates. Tests cover missing and empty attributes, unrelated attribute preservation, exact permission replacement, and tenant safety. A first Pester run exposed a null `requiredActions` array issue; the null case was guarded.

The StrictMode fix was validated with mocked REST; the earlier Pester result was **10/10 passed**, followed by a later **12/12** run recorded below. The user confirmed that `Initialize-KeycloakUsers.ps1` completed successfully: both profiles were updated, explicit permissions synchronized, and existing passwords preserved because `-ResetPasswords` was not used. At the time of this entry, live provisioning did not verify browser login or protected API authorization; those were later confirmed separately in §11. No frontend or API code changed in the provisioning fix.

### 9. Live Keycloak provisioning and infrastructure verification — user-confirmed

The user reported that local Keycloak Docker health and OIDC discovery succeeded, and that `Initialize-KeycloakUsers.ps1` completed successfully. It updated both profiles, synchronized explicit permissions, and preserved existing passwords without `-ResetPasswords`. Those setup checks were originally distinct from end-to-end verification; fresh browser login and protected API outcomes were later confirmed separately in §11. No frontend or API code changed in the provisioning fix.


## Recorded commands and outcomes

Commands prescribed for reproducible local operation (run in separate PowerShell terminals where indicated):

```powershell
# Repository root: prepare local config/TLS and Keycloak
Copy-Item .env.example .env
./scripts/Setup-KeycloakTls.ps1
docker compose up -d --wait
docker compose ps

# Repository root: initialize or safely synchronize demo users
./scripts/Initialize-KeycloakUsers.ps1

# Terminal 1, repository root: API
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project src/AgentPlatform.Api/AgentPlatform.Api.csproj -- --urls http://127.0.0.1:5080

# Terminal 2, repository root then web folder: frontend
Copy-Item web/.env.example web/.env.local
Set-Location web
npm install
npm run dev

# Repository root: API build and suite
dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release

# web folder: frontend checks
npm test -- --run
npm run build

# Repository root: mocked Pester provisioning suite
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/tests/KeycloakDemoUserProvisioning.Tests.ps1
```

The last command is process-scoped. It does not change user or machine policy. In the actual run direct Pester invocation was blocked by execution policy; a separate PowerShell process with bypass completed the suite. The exact encoded command/wrapper used for the successful run is not preserved, so the command above is a reproducible equivalent to verify against the local PowerShell/Pester version, not a verbatim transcript.

Last available execution reports: .NET Release build succeeded with **0 warnings and 0 errors**; API suite **125 passed**; frontend suite **14 passed**; frontend production build succeeded; Pester **10 passed, 0 failed, 0 skipped**; `git diff --check` exited successfully (line-ending warnings were reported). These are historical reported results; run again on the current checkout. The Pester suite did not touch Keycloak. Synthetic API token/JWKS tests did not use the live realm.

## Decisions and boundaries to preserve

- Keep API and Keycloak loopback-only; no reverse-proxy or forwarded-header support.
- Keep RejectAll as default; opt in only to local Keycloak config.
- Require HTTPS OIDC metadata and normal certificate trust.
- Keep explicit exact issuer/audience/algorithm and claim/permission allowlists.
- Never infer application permissions from roles/groups.
- Keep tokens in memory, do not log or persist them.
- Keep tool and MCP execution disabled.
- Do not delete the Keycloak volume as a routine step; `docker compose down -v` is destructive.
- Live Keycloak health, discovery, profile provisioning, explicit permission synchronization, and no-reset password preservation have been user-confirmed.

## Gaps in available history

Some task prompts arrived as attachments whose full contents were not retained in this context; this log summarizes their stated objectives, not exact wording. Exact dates for each implementation/test run, full stdout transcripts, exact original Pester invocation, live realm Admin API audit events, and post-fix browser/API response captures are unavailable. The successful live provisioning, health, and discovery results are recorded from the user's confirmation rather than independently re-run in this documentation update. No claims are made about those missing artifacts. This log intentionally contains no usernames beyond the synthetic account names, no personal information, and no credentials or tokens.

### 10. Milestone 1C claim-integrity diagnosis and current verification — 2026-12-05

The generic `TOKEN_CLAIM_INTEGRITY_FAILED` path was traced from JwtBearer `OnTokenValidated` to `JwtPayloadClaimIntegrity.IsValid`. Safe, read-only inspection of live Keycloak client scopes found that `agent-platform-web` did not have a direct Subject mapper, while the API requires a non-empty `sub`. The API also incorrectly treated absent `nbf` as a claim-integrity failure even though `nbf` is optional. The live token was not decoded or logged; therefore the exact branch taken for the historical token cannot be distinguished from the generic event alone. Both confirmed compatibility defects were corrected without relaxing issuer, audience, signature, RS256, required expiry, duplicate-claim, tenant, or permission checks.

The realm import now defines `agent-platform-subject`; a targeted Admin API operation added its Subject mapper and attached that scope as a default scope to the existing `agent-platform-web` client. Read-after-write confirmed the association. No users, passwords, roles, or permissions were changed. A fresh login is necessary to obtain a token containing the corrected subject claim.

Current verification commands/results:

- `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release` — **126 passed, 0 failed, 0 skipped**.
- `dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release` — **succeeded, 0 warnings, 0 errors**.
- `npm.cmd test -- --run` — **14 passed**; `npm.cmd run build` — **succeeded**.
- `powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/tests/KeycloakDemoUserProvisioning.Tests.ps1` — **10 passed, 0 failed, 0 skipped**, exit code 0. The bypass was process-scoped; no execution policy was changed.
- OIDC discovery succeeded with normal TLS validation. `/health` and `/api/health` returned 200 anonymously; protected `/api/user` and `/api/admin` returned 401 without credentials. The frontend root and `/api/health` proxy returned 200.

At the time of this earlier entry, live authenticated acceptance was pending. The user has since confirmed the fresh login and protected API/mock-agent outcomes in the dated finalization record below. The earlier API tests used synthetic tokens, and logout remains pending. Docker CLI availability and the preceding safe-handling statements are historical for that execution.

## 11. Milestone 1C local browser acceptance and final review status — 2026-12-05

### User-confirmed live browser results

The user confirmed these results from browser screenshots after fresh login:

- **local-user:** dashboard/login PASS; API connected PASS; `/api/user` HTTP **200**; `/api/admin` HTTP **403** as expected; permitted mock-agent request PASS.
- **local-admin:** dashboard/login PASS; API connected PASS; `/api/user` HTTP **200**; `/api/admin` HTTP **200**; permitted mock-agent request PASS.

These are user-confirmed browser results and are not represented as tests independently executed by this documentation update. They complete the local Keycloak/OIDC authentication and authorization acceptance criteria for the demonstrated operations.

### Latest recorded automated results

- API suite: **129 passed, 0 failed, 0 skipped**.
- API Release build: **0 warnings, 0 errors**.
- Frontend suite: **14 passed**; production build succeeded.
- Keycloak provisioning Pester suite: **12 passed, 0 failed** (mocked REST, process-scoped execution-policy bypass).

These are the latest recorded results from prior implementation work. No test suite was rerun because this update changes documentation only.

### Remaining status

Logout, in-memory session clearing, and denial of a protected operation after logout remain **pending**; no success is claimed. This local milestone does not establish production OIDC or Entra ID readiness, MCP/tool execution, or production deployment readiness. No implementation, test, credential, or Keycloak state was changed as part of this documentation update.
