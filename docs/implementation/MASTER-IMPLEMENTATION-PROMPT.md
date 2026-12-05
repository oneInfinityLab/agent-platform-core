# Agent Platform Core — Master Implementation & M6 Completion Prompt

**Repository:** `oneInfinityLab/agent-platform-core`  
**Working branch reported by latest Codex run:** `feature/milestone-1c-oidc-authentication`  
**Local path:** `C:\\Projects\\2026\\Presales Agent\\agent-platform-core`  
**Latest incorporated report:** 2026-12-05 TLS remediation and strict OIDC discovery successful; API 141/141 and Pester 12/12 passed; M6 explicitly not verified.

> This document is the authoritative execution contract. Always inspect the actual repository and local environment first. This report is historical evidence, not permission to assume the current branch, HEAD, files or runtime state.


## Latest Codex delivery report — hybrid UI implemented; live M6 blocked (2026-12-05)

The latest local Codex report states that the hybrid application surfaces and API support were implemented, but live Keycloak browser verification was not completed.

**Reported UI/API work**
- Workspace: authenticated conversation view, mock-agent responses explicitly labelled, protected synthetic catalog search, existing allowlisted GenUI renderer.
- Tools: live tools/list registry metadata including schema, required permission, side-effect class, timeout and size limits.
- Approvals: same-tenant admin queue, requester-only status, separate-admin approval and single-use execution.
- History: conversation reopening and associated tool outcomes, scoped by authenticated user and tenant.
- Admin Console: health, API-verified admin capability, safe diagnostics, tool metadata and approval access.
- Added owner/tenant conversation checks before associating tool execution with history.
- No package added.

**403 investigation**
- The safe log for diagnostic AP-0354B0F8AB5C4DE5 identifies POST /api/mcp but does not establish caller identity or approval state.
- Code-supported explanation: the former UI attempted tools/call immediately after creating a pending approval; API correctly denied execution before approval. API tests reproduced this premature-call denial.
- UI now enables execution only after the original requester reads an approved status.
- Historical request's precise state cannot be proven from its redacted log. Do not claim the historical identity or exact request state is known.

**Reported verification**
- API Release tests: 142 passed, 0 failed, 0 skipped.
- API Release build: 0 warnings/errors.
- Frontend tests: 21 passed across 4 files.
- Frontend production build passed.
- Pester provisioning tests: 12 passed.
- git diff --check passed.
- Relative Markdown links passed for 9 changed/untracked Markdown files.
- Secret-pattern scan found no credentials, JWTs or private keys; one synthetic fixture password-like pattern was reviewed without printing its value.
- Vite page, API health on port 5081 and Vite-proxied health returned HTTP 200.
- Fresh PowerShell OIDC discovery failed during TLS receive; curl.exe reported SEC_E_NO_CREDENTIALS and HTTP status 000.
- Docker CLI was unavailable in that Codex execution environment.
- Browser automation failed to initialize with a Node kernel assets path error.
- The API process on 5081 was left running and holds Release outputs open; it does not serve the newly added API routes.
- No live login, separate-admin approval, browser GenUI, logout or actual API-process-restart history check was verified. Store recreation tests do not prove process-restart persistence.
- M6 remains incomplete.

**Reported repository state**
- Branch: feature/milestone-1c-oidc-authentication.
- HEAD: df108e2eb484fd7197072d031a94e132e972b68d.
- Nothing staged or committed; no push, merge or branch change.
- Modified files include API application, approval workflow, read-only executor, conversation persistence, tool contracts, security/approval/persistence tests, web App.tsx/styles.css, handoff and local Keycloak validation checklist. New web/src/App.test.tsx. Other dirty/untracked files preserved.

**Immediate next action — restore the existing local TLS runtime, do not rotate certificates**
1. Re-inspect actual Windows host processes, ports, Docker availability and compose state. Distinguish the Codex execution environment from the user's Windows host; Docker being unavailable in one shell does not prove it is unavailable in the user's normal terminal.
2. Inspect whether the previously created CRL responder on port 8765 is running and whether the current CRL is still valid. The last reported CRL expiry was 2026-12-12 14:27 UTC.
3. Inspect the existing TLS Compose override and Keycloak container configuration. Reuse the previously created certificate, CA, CRL and backups; do not recreate or reinstall them.
4. Start the CRL responder before OIDC discovery/API startup. If Docker is available in the user's normal Windows session, start/reuse Keycloak with the existing Compose override and preserve its named data volume.
5. Verify Windows Schannel and strict .NET OIDC discovery against the exact issuer URL with revocation checking enabled. Do not bypass TLS or revocation.
6. If the host prerequisites cannot be reached from Codex, stop and provide exact PowerShell commands for the user to run in their normal Windows terminal. Do not invent a successful state.
7. Once discovery succeeds, stop the stale API process gracefully, rebuild the current API Release output, restart API on 5081 with KeycloakLocal / OIDC-JWT, and verify the newly added routes are actually served.
8. Then verify browser login and both roles, protected catalog search, approval lifecycle, GenUI, history after actual API process restart and logout.

Do not change certificates, Windows trust stores, Keycloak credentials/data/volumes, or authorization policy unless a new concrete defect is demonstrated and separately authorized. No TLS/revocation bypass. Preserve dirty worktree and no Git staging/commit/push/branch changes.

## Execution priority override — complete the Hybrid UX in one delivery

The user has explicitly changed the delivery preference: do **not** stop after Phase 1 and do not ask for approval between UX phases. Target the complete, usable Hybrid UX and end-to-end local demo in one focused Codex execution, reusing existing implementation and minimizing token/time consumption.

This override changes delivery sequencing, not security or Git safety:
- Execute the reality check, fix the evidenced 403/integration defects, and implement the Agent Workspace, Tools, Approvals, History and Developer/Admin Console in the same delivery.
- Wire all screens to existing backend contracts/services. Add only the smallest safe API/read-model capability where a required screen genuinely has no existing backend surface; document every addition and test its authorization/tenant isolation.
- Complete the actual user and admin journeys: login, conversation, protected catalog search, structured GenUI result, approval request, separate same-tenant admin approval, single-use execution, history, API restart persistence and logout.
- Verify role/permission denial paths, wrong-tenant/self-approval/replay/expiry behavior where implemented.
- Run full API/frontend/Pester/build checks and browser verification where available.
- Do not stop after a plan, a UI mock, Phase 1, or a green unit-test suite. Continue through all UX areas and end-to-end verification in the same execution unless a real external blocker prevents it.
- Optimize for fast completion: reuse current components and styles, avoid new dependencies unless essential, omit speculative features, and prioritize the smallest complete coherent product.
- If browser automation is unavailable, use the best available real browser/manual verification instructions and API integration tests, but explicitly mark browser-only acceptance as unverified. Never claim end-to-end success without evidence.
- Report all screens implemented, exact flows verified, test results, changed files, remaining blockers and a concise runbook.

The detailed phase breakdown in HYBRID-UX-IMPLEMENTATION-PLAN.md remains the scope reference, but the user has authorized completing all phases in one delivery rather than pausing after each phase.

## Approved product direction — Hybrid UX (2026-12-05)

The user selected **Hybrid: Agent Workspace + Developer/Admin Console**, with a **modern enterprise** visual direction. The approved detailed scope and phased implementation plan is:

- [Hybrid UX Scope & Implementation Plan](HYBRID-UX-IMPLEMENTATION-PLAN.md)

This is now the UX execution contract. Key decisions:
- One React application, one identity system, one API/backend and one agent runtime; two role-aware experiences.
- Default landing experience is the Agent Workspace: conversations, real execution status, validated structured results and history.
- Developer/Admin Console exposes existing tool metadata, safe operational diagnostics, identity/access summaries and approvals.
- Approvals and History are first-class navigation areas; approval UI must use the existing backend approval path.
- Reuse existing Keycloak/OIDC, authorization, orchestration, catalog.search, limited MCP-style approval path, allowlisted catalog-results GenUI and owner/tenant-scoped persistence.
- Do not invent API routes/contracts or show mock responses as real agent execution.
- Phase 0 must inspect the actual dirty local checkout and trace the current screenshot's 403 from browser action through API policy and orchestration. Verify the actual authenticated identity and effective permission mapping without exposing tokens.
- Phase 1 delivers the usable Workspace and proves a real local-user catalog interaction in the browser. Do not proceed to Phase 2/3 until this works.
- Phase 2 delivers backend-connected Approvals and History, including separate-admin approval and persistence across API restart.
- Phase 3 delivers the Developer/Admin Console using existing safe backend data.
- Phase 4 hardens accessibility, responsiveness, errors, tests and demo evidence.
- Preserve all current security, tenant-isolation, local data and Git safety rules. No backend rebuild, new database, broad MCP implementation, Entra expansion, Azure/Icertis dependency, or unrelated infrastructure work is authorized by this UX decision.

**Immediate next task:** execute Phase 0 of the UX plan, diagnose the existing 403 and map the current frontend/backend contracts. Then implement only the smallest Phase 1 changes needed to make the actual Workspace flow work. The current screenshot is not an acceptable final product experience. M6 remains incomplete until the live acceptance criteria are demonstrated.


### Latest verification update — local TLS remediation successful; M6 still incomplete (2026-12-05)

The latest Codex report confirms that local Keycloak TLS/OIDC backchannel remediation was completed without disabling certificate validation or revocation checking.

**Certificate and revocation**
- A local development CA and localhost server certificate were created. The certificate has SANs DNS:localhost and IP:127.0.0.1, server-authentication EKU, and a signed CRL distribution point at http://127.0.0.1:8765/agent-platform-dev.crl.
- The CRL responder returned the signed DER CRL. Windows online chain building succeeded.
- A strict .NET request to the live Keycloak discovery URL returned HTTP 200 with the expected issuer. Schannel curl and PowerShell discovery also returned HTTP 200. A strict OpenSSL live handshake with the CA and CRL returned verification code 0; the presented certificate matched the candidate.
- The API OIDC handler explicitly enables CheckCertificateRevocationList; a regression test covers this policy.
- The new root was installed in CurrentUser\\Root only. No machine-wide trust-store change was made.
- Keycloak uses read-only mounts from the local TLS Compose override for the new full-chain certificate and server key. The existing agent-platform-core_keycloak-data volume was retained; no realm or Keycloak data was reset.
- Original certificate/CA material and compose.yaml were backed up under %LOCALAPPDATA%\\AgentPlatformCore\\backups\\keycloak-tls-20261205-195506. The backup directory is current-user restricted; reported hashes match all five originals. Original certificate files remain unchanged.
- CA, certificate, private keys, CRL server and Compose override are under %LOCALAPPDATA%\\AgentPlatformCore\\oidc-ca-20261205-195506. Do not commit or expose these files or private keys.
- **Operational expiry:** the current CRL expires 2026-12-12 14:27 UTC. The loopback CRL responder on port 8765 must be running before the API performs revocation-checked OIDC requests, and the CRL must be renewed before expiry.
- certutil -urlfetch -verify reported the leaf revocation check passed and exited 0, but also printed an incomplete-chain diagnostic. Record this nuance; do not overstate that command as an entirely clean chain report. Current-user chain build, strict .NET, Schannel curl and strict OpenSSL live checks succeeded.

**API and test verification**
- API Release build: passed, 0 warnings and 0 errors.
- API tests: 141/141 passed.
- Provisioning Pester tests: 12/12 passed. The tenant-protection assertion was changed to compare the exact exception message because Pester 3.4.0 under PowerShell 7.6.4 failed Should Throw even for a trivial throw probe; the guard itself threw the expected exception.
- git diff --check: passed.
- API and Vite-proxied health: HTTP 200. Anonymous /api/user and /api/admin: HTTP 401.
- Keycloak container healthy; OIDC discovery returned HTTP 200 through Windows TLS and strict .NET.
- API was rebuilt/restarted on port 5081 with KeycloakLocal / OIDC-JWT; no OIDC metadata/TLS errors were reported.

**Files changed in this remediation**
- src/AgentPlatform.Api/AgentPlatformApplication.cs
- tests/AgentPlatform.Api.Tests/Security/OidcJwtAuthenticationIntegrationTests.cs
- scripts/tests/KeycloakDemoUserProvisioning.Tests.ps1

**M6 remains incomplete.** Browser automation could not initialize (failed to write kernel assets: The system cannot find the path specified). No real local-user/local-admin login, catalog search, separate-admin approval, browser GenUI rendering, or conversation persistence across an authenticated API restart was verified. Existing persistence tests cover store recreation, not the full authenticated restart scenario.

**Reported repository state:** branch feature/milestone-1c-oidc-authentication; HEAD df108e2eb484fd7197072d031a94e132e972b68d. Existing dirty and untracked work was preserved. No staging, commits, pushes, merges or branch changes occurred.

**Reported startup sequence:** start the loopback CRL responder on port 8765 first, then run Docker Compose with the TLS override, then start the API in KeycloakLocal on port 5081, then start Vite. The exact commands and local certificate directory are in the Codex handoff/report; re-check actual paths and process state before running them. Do not assume services or the CRL responder survive a reboot.

**Next priority:** keep the CRL responder and certificate chain healthy, then complete and verify the actual browser/user/admin M6 workflow in the existing demo guide. Do not repeat TLS remediation or rebuild M1D–M5 absent a newly demonstrated defect. M6 can be marked complete only after all acceptance criteria in this document are exercised.


### Latest verification update — TLS diagnosis and M6 still blocked

The most recent Codex verification report states:

- Branch: `feature/milestone-1c-oidc-authentication`; HEAD: `df108e2eb484fd7197072d031a94e132e972b68d`.
- The local Keycloak container reports healthy. API health on `127.0.0.1:5081` and Vite-proxied health on `127.0.0.1:5173` both return HTTP 200. Unauthenticated `/api/user` returns HTTP 401.
- Windows curl reports `CRYPT_E_NO_REVOCATION_CHECK`; PowerShell reports `SEC_E_NO_CREDENTIALS` during local OIDC discovery.
- The local leaf certificate and mkcert root were reported valid, but neither advertises CRL or OCSP revocation metadata. The current Windows user's root store does not contain the mkcert root.
- Node.js returned HTTP 200 for discovery with the existing public mkcert root explicitly supplied as a trust anchor, and the expected issuer was observed. This is diagnostic only: it does not prove Windows Schannel, the .NET API, or browser TLS works, and it does not establish revocation checking.
- No certificate, trust-store, Keycloak, repository, or Git changes were made. TLS validation was not bypassed.
- API Release build succeeded with 0 warnings/errors; API tests 140/140 passed; frontend tests 19/19 passed; frontend production build succeeded.
- Pester 3.4.0 reported 11 passed and 1 failed at the tenant-protection `Should Throw` assertion. A direct invocation of the same function did throw the expected tenant-mismatch error. The provisioning implementation and test were not changed.
- `git diff --check` passed.
- Browser automation was unavailable. No live user/admin login, connected approval flow, GenUI browser rendering, or persistence across an actual API restart was verified.
- The working tree remained dirty and unchanged; no repository files or Git history were modified.

**Status remains M6 incomplete.** Treat the above as evidence from that run, not guaranteed current state; re-check before acting.

---

## 1. Mission and immediate priority

Continue the existing implementation toward a genuinely verified local M6 demonstration. **Do not restart the project, recreate completed work, or blindly repeat the previous broad implementation prompt.** The next task is to inspect the latest partial implementation, resolve the live Keycloak/OIDC TLS discovery failure safely, and verify the end-to-end flow. Implement only the missing pieces necessary to reach the acceptance criteria below.

Use Codex first. Antigravity is a fallback only if Codex genuinely stalls or cannot safely resolve a blocker.

## 2. Latest Codex report — current known implementation

The latest report says the run remained on `feature/milestone-1c-oidc-authentication` at HEAD `df108e2eb484fd7197072d031a94e132e972b68d`, with a dirty working tree and no staging/commit/push/merge/branch changes.

### Implemented or partially implemented

- **M1D:** Synthetic provider-neutral contract and claim-mapping tests only. No Entra runtime support or multi-issuer mode.
- **M2:** Protected `catalog.search`, compiled-in read-only query over synthetic catalog data; constrained schema validation and `agent:respond` authorization before execution. No file, shell, external-network or mutation capability.
- **M3:** Small local JSON-RPC `tools/list` and approval-gated `tools/call`. Approval requires a different same-tenant `agent:admin` identity, expires after ten minutes and is single-use. This is not a general interoperable MCP client/transport.
- **M4:** Versioned `catalog-results` GenUI contract and allowlisted React renderer. Unknown component names, versions and shapes rejected. Broader interactive components and model-generated UI are not implemented.
- **M5:** Owner/tenant-scoped conversation store, bounded atomic local JSON-file provider, history endpoints and minimal tool outcome history. Single-process demo persistence only; not relational, encrypted or production-grade.
- Security controls retained: `RejectAll` default, strict single issuer/audience, RS256, permission allowlists and loopback-only API binding.
- No Entra configuration, Keycloak data, credentials or local environment files changed.

### Reported verification

- API Release build passed: 0 warnings, 0 errors.
- API suite: **140 passed, 0 failed, 0 skipped**.
- Frontend suite: **19 passed** across 3 files.
- Frontend production build passed.
- Keycloak provisioning Pester suite: **12 passed** using `Invoke-Pester -Script`, with process-scoped execution-policy bypass.
- `git diff --check` passed.
- Relative Markdown links passed.
- Secret-pattern scan of changed and untracked files found no matches.
- API health at `http://127.0.0.1:5081/api/health` and Vite-proxied health at `http://127.0.0.1:5173/api/health` returned HTTP 200.
- .NET verification used existing local assets with `--no-restore`; no new NuGet restore was attempted after an earlier `NU1301`.

### M6 blockers / unverified items

- Live OIDC discovery to `https://localhost:8443/realms/agent-platform/.well-known/openid-configuration` fails during TLS negotiation with Windows Schannel `SEC_E_NO_CREDENTIALS`.
- TLS validation was not bypassed. **Do not bypass it.**
- Docker CLI was unavailable in the reported environment.
- Browser automation could not initialize its Node kernel assets.
- No live login, post-restart browser history, approval workflow or browser logout was verified.
- M6 is **not complete**.

### Reported local startup

```powershell
# Keycloak, from repository root
docker compose up -d --wait

# API
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project .\src\AgentPlatform.Api\AgentPlatform.Api.csproj --configuration Release -- --urls http://127.0.0.1:5081

# Frontend, from web\
npm.cmd run dev -- --host 127.0.0.1
```

Existing ignored `web/.env.local` proxy target is reported as `http://127.0.0.1:5081`. Do not print, overwrite, commit or regenerate it. If services already occupy these ports, inspect and use existing processes; do not start duplicates.

### Reported working-tree state

Modified tracked files:
- `README.md`
- `docs/architecture/system-overview.md`
- `docs/decisions/0008-tool-registry-and-execution-boundary.md`
- `docs/development/codex-handoff.md`
- `docs/development/setup.md`
- `docs/roadmap/README.md`
- `docs/security/security-baseline.md`
- `src/AgentPlatform.Api/AgentPlatformApplication.cs`
- `src/AgentPlatform.Api/Agents/AgentRequest.cs`
- `src/AgentPlatform.Api/Agents/AgentResponse.cs`
- `tests/AgentPlatform.Api.Tests/Security/OidcJwtAuthenticationIntegrationTests.cs`
- `web/src/App.tsx`

New untracked implementation/tests reported under:
- `src/AgentPlatform.Api/Persistence/`
- `src/AgentPlatform.Api/Tools/`
- `tests/AgentPlatform.Api.Tests/Persistence/`
- `tests/AgentPlatform.Api.Tests/Tools/`
- `web/src/genui/`

Pre-existing user changes also include:
- Modified `docs/local-keycloak-validation-checklist.md`.
- Untracked M1D plan `docs/roadmap/milestone-1d-identity-provider-portability.md`.

Ignored `agent-platform-core.code-workspace`, local environment files and certificates were reported untouched.

**Reconfirm every item. Do not assume this is still the current state.**

---

## 3. Non-negotiable safety and Git rules

1. Preserve all tracked modifications, untracked files, ignored local configuration, secrets, certificates, Keycloak data and user data.
2. No `reset`, `clean`, `stash`, branch switch, rebase, force push, deleting user files or other destructive operations.
3. Do not stage, commit, push, merge, tag or publish from the local Codex session. No Git operations unless the user separately authorizes them.
4. Do not change existing Keycloak realm/users/passwords, Docker volumes, certificates or ignored `.env` files to work around the issue.
5. Never expose secrets or tokens in output or documentation.
6. Never disable TLS validation, use insecure certificate callbacks, turn off issuer/audience/signature validation, or weaken authorization.
7. Preserve `RejectAll` fail-closed behavior, RS256, exact issuer/audience checks, permission allowlists, tenant/resource isolation and loopback-only API binding.
8. Do not add production Entra credentials, tenant dependencies or multi-issuer runtime support.
9. Clearly label mocks, synthetic data, partial MCP support and demo-only persistence.
10. If a blocker remains, record evidence and continue with independent safe work.

---

## 4. Immediate execution plan

### Step A — Inspect and protect the real state

- Confirm repository root, branch, HEAD, remotes, index/worktree status and ignored local configuration without printing secret contents.
- Identify all pre-existing modifications and untracked paths.
- Read the current source, ADRs, M1D roadmap, README, setup, handoff, security baseline and Keycloak validation checklist.
- Inspect the actual M2–M5 implementation and tests. Verify the report matches the code.
- Do not discard or overwrite any work.
- Check whether the GitHub-hosted master prompt has advanced the remote branch independently; do not pull, merge or rebase automatically.

### Step B — Diagnose and resolve Keycloak TLS/OIDC discovery

The immediate technical blocker is Windows Schannel/curl revocation and trust handling during local HTTPS discovery on port 8443. Latest diagnostics include curl `CRYPT_E_NO_REVOCATION_CHECK`, PowerShell `SEC_E_NO_CREDENTIALS`, absent CRL/OCSP metadata on the local leaf/root certificates, and a mkcert root absent from the current user's root store. Node discovery succeeds only when the public mkcert root is explicitly supplied; this does not validate the Windows/.NET/browser path.

Investigate systematically, without weakening TLS:

1. Inspect Docker availability, running containers, compose status, port ownership and Keycloak logs.
2. If Docker is unavailable, identify whether the intended local Keycloak container/runtime can be started safely; do not install software or change system-wide settings without user authorization.
3. Inspect certificate file existence, certificate chain, SANs, issuer, validity, key/certificate pairing, server TLS configuration and client trust state. Never print private-key material.
4. Determine whether the certificate is trusted by the Windows trust store and whether the server presents the expected certificate.
5. Verify local name resolution and that `localhost` resolves as expected for the service.
6. Test the TLS handshake and OIDC discovery endpoint using appropriate Windows-native tools and explain the exact failure stage.
7. Make only the smallest repository-owned configuration fix if evidence supports it. Do not alter user certificates or trust stores silently.
8. Do not use `DangerousAcceptAnyServerCertificateValidator`, disabled certificate validation, HTTP metadata for an HTTPS issuer, or any equivalent workaround.
9. Re-test the exact discovery URL and validate issuer, endpoints and signing-key metadata against the configured issuer.
10. Do not assume importing the existing mkcert root alone fixes this: the reported certificates have no CRL/OCSP revocation metadata, and curl explicitly reports `CRYPT_E_NO_REVOCATION_CHECK`. Establish which Windows revocation policy/provider is failing and whether the certificate-generation approach can produce a chain compatible with the required Windows revocation checks. Do not invent CRL/OCSP endpoints or suppress revocation checking.
11. If a safe fix requires a new local development CA/certificate, first explain the impact and request user authorization before changing trust stores or replacing local certs. Preserve current certs, Keycloak data and local configuration; do not silently rotate them.
12. If remediation requires a user/system trust action, provide precise safe instructions and continue independent verification while waiting.

### Step C — Verify M1D through M5 implementation

Do not expand scope indiscriminately. Confirm actual behavior and fill only material gaps:

- **M1D:** tests prove identity mapping and explicit permission behavior; document Entra compatibility questions as unresolved/deferred. No Entra runtime implementation or multi-issuer support.
- **M2:** catalog tool is genuinely executed, protected by `agent:respond`, schema validated, read-only and tenant-safe.
- **M3:** local JSON-RPC tools/list and approval-gated tools/call are validated; approval is same-tenant, different admin identity, time-limited and single-use. Clearly document that this is a limited local protocol path, not general MCP interoperability. Test expiry, replay, wrong tenant, same approver/caller and unauthorized calls.
- **M4:** `catalog-results` contract is validated and rendered only through the allowlist; invalid versions/shapes/components rejected. Document broader GenUI as future work.
- **M5:** conversation history is owner/tenant scoped and survives API restart. Test atomic-write behavior and malformed/corrupt data handling. Document single-process JSON storage limitations. Do not introduce a database merely to satisfy an earlier aspirational prompt unless a real requirement or defect justifies it.

Check that the actual agent request path composes orchestration, tool discovery, approval, execution and GenUI rather than exposing disconnected endpoints. Do not claim model-driven tool selection if the model is not actually involved.

### Step D — Verify actual M6 workflow

After TLS/OIDC is working, perform live local verification with the existing Keycloak users:

1. Start or reuse Keycloak, API and frontend without duplicate processes.
2. Confirm OIDC discovery and API health.
3. Sign in as the existing local user.
4. Confirm allowed user operations and denied admin operations.
5. Exercise the real catalog search tool.
6. Exercise MCP-style discovery and approval with the separate same-tenant admin identity.
7. Verify approval cannot be replayed, used by the wrong tenant, or approved by the caller.
8. Render the catalog GenUI response in the browser.
9. Verify conversation/tool outcome history.
10. Restart only the API process (not Keycloak data/volume) and verify persisted history is still retrievable.
11. Verify logout and fresh login if possible.
12. Capture exact browser/API evidence without exposing credentials or tokens.

If browser automation remains unavailable, use safe HTTP/API integration tests and clearly state that browser UX remains unverified. Do not claim a live browser demonstration.

### Step E — Final verification

Re-run relevant tests/builds after any changes:

- API Release build.
- Full API suite.
- Frontend tests.
- Frontend production build.
- Keycloak provisioning Pester suite if environment supports it. The latest environment had Pester 3.4.0 and reported 11 passed / 1 failed at a `Should Throw` tenant-protection assertion, while direct invocation threw as expected. Reproduce the failure, determine whether it is a Pester-version/assertion compatibility issue or a real defect, and make the smallest test-only compatibility correction if justified. Do not upgrade or install modules system-wide without user authorization; report the exact Pester version and result.
- `git diff --check`.
- Secret-pattern scan of changed/untracked files without printing secrets.
- Relative Markdown links.
- Live health and OIDC discovery checks.
- End-to-end integration tests, including approval and persistence restart.

Use `--no-restore` only when required by the offline environment; report that a fresh NuGet restore was not verified. Never imply that cached assets prove a clean restore.

---

## 5. Scope boundaries and honest completion criteria

The following are acceptable limitations for this local review build if accurately labelled:

- M1D synthetic contract tests without Entra runtime support.
- One configured OIDC issuer.
- Synthetic catalog data.
- Local JSON-RPC MCP-style integration rather than full MCP transport interoperability.
- Limited `catalog-results` GenUI renderer rather than a broad component framework.
- Single-process local JSON persistence rather than production database infrastructure.
- Mock model provider, provided the real orchestration/security/tool/persistence/rendering paths are exercised.

Do not add large features simply to match an aspirational checklist when the smaller integrated demo can be verified safely. Prioritize a connected vertical slice and truthful documentation.

**M6 acceptance requires:** live Keycloak authentication and authorization; a real protected read-only tool execution; the approval-gated local MCP-style call; a rendered GenUI result; persisted conversation/tool history surviving API restart; and demonstrated denial paths. If any of these cannot be verified, M6 remains incomplete.

---

## 6. Final report format

Report:

### Repository safety
- Actual branch and HEAD.
- Starting/ending index and worktree status.
- Pre-existing changes preserved.
- Files changed by this run.
- Confirmation no unauthorized Git operations occurred.

### Layer status
For M1D, M2, M3, M4 and M5: implemented/verified, partial, mocked or deferred.

For M6: complete only if every acceptance item above was exercised; otherwise incomplete with exact blockers.

### TLS/OIDC diagnosis
- Root cause supported by evidence.
- Files/configuration changed, if any.
- Whether OIDC discovery now succeeds.
- Any manual trust/system action still required.

### Verification
- Exact commands and results/counts.
- API/frontend/Pester tests and builds.
- Health and OIDC discovery results.
- Live browser/API flow evidence.
- API restart persistence evidence.
- Restore/network limitations.

### Runbook and remaining gaps
- Exact startup/shutdown commands.
- URLs and existing test-user flow (never include passwords).
- Known security, MCP, GenUI, persistence and production-readiness limitations.
- Anything not verified.

Do not report success based solely on unit tests, health checks or a mock response.

---

## Definition of success

A user can start the local system with the documented commands, authenticate through the real local Keycloak OIDC provider, submit a request, execute the protected catalog tool, complete the separate-admin approval flow, see the validated GenUI result, and retrieve the conversation/tool history after restarting the API.

**Start by inspecting the actual dirty working tree and diagnosing the Keycloak TLS/OIDC discovery failure. Then complete and verify the connected M6 path. Do not rebuild already implemented layers or return only a plan.**


## Handover to Antigravity / Claude Code

The user has exhausted the available Codex token budget and authorized a handover to Antigravity or Claude Code. Use the dedicated takeover runbook:

- [M6 Agent Handoff — Antigravity / Claude Code](M6-AGENT-HANDOFF.md)

**Important:** First inspect the local worktree and create a local checkpoint commit containing only verified Codex-authored implementation changes. Preserve pre-existing user modifications and untracked files; do not stage everything. Local commit is authorized; pushing is not. Then recover the existing TLS/Keycloak runtime, rebuild/restart the stale API, and complete the actual browser acceptance flow. The runbook contains the exact reported file list, recovery sequence, security restrictions and M6 acceptance criteria.

The latest Codex implementation remains locally reported as dirty/uncommitted at the last known HEAD. A GitHub documentation commit does not commit or transfer those local source changes. The takeover agent must work in the actual local repository to checkpoint them.


## Branching correction — dedicated M6 feature branch (2026-12-05)

The repository's default branch is `main`; `develop` is the integration branch. Existing feature branches include `feature/solution-skeleton` and `feature/milestone-1c-oidc-authentication`.

A dedicated branch, **`feature/m6-finalization`**, has now been created from the latest remote tip of `feature/milestone-1c-oidc-authentication` (`8fc5d4281e3d6e0481d1aa55478495dc28f60c0e`). Use `feature/m6-finalization` for the takeover and remaining M6 work.

The last reported local Codex HEAD (`df108e2eb484fd7197072d031a94e132e972b68d`) is an ancestor of that remote tip. The remote milestone branch contains 13 commits after that local HEAD, with the compare response showing five changed documentation paths. The Codex source changes are still reported as uncommitted locally and are not part of the remote branch automatically.

**Local migration is still required:** commit only verified Codex-authored changes on the current local branch; fetch origin; create/check out local `feature/m6-finalization` tracking `origin/feature/m6-finalization`; cherry-pick the Codex checkpoint commit; verify both handoff docs and source changes are present. Preserve unrelated user changes. Do not push unless explicitly authorized. Do not claim local branch migration until the user-side repository confirms it.

Branch model: `main` = stable/release; `develop` = integration; `feature/*` = isolated work. After M6 acceptance/review, merge the feature into `develop`; promote `develop` to `main) only through the release process. No merge to develop/main is authorized during this handoff.

See [M6 Agent Handoff](M6-AGENT-HANDOFF.md) for exact local checkpoint and migration steps.
