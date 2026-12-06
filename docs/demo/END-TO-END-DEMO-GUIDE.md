# Agent Platform Core — Local End-to-End Demo Guide

**Status:** Verified on `develop` (`v0.2.2`, 2026-12-06) — M6 live Chrome walkthrough, PostgreSQL `5432` + `POST /api/knowledge/documents`, Answer Receipts, and CI all verified.  
**Repository:** `oneInfinityLab/agent-platform-core`  
**Branch:** `develop` (`v0.2.2`)

> This guide reflects the verified `v0.2.2` baseline on `develop`. Live M6 browser verification ran in `KeycloakLocal` + `Mock` + `LocalFile` mode, while PostgreSQL (`5432`), `POST /api/knowledge/documents`, cross-tenant SQL isolation, and the `SemanticKernelModelProvider` OpenAI HTTP wire path were verified live against `postgres:17-alpine` (`v0.2.2`). External OpenAI calls remain opt-in via `.NET` User Secrets or `ModelProvider__ApiKey`.

## Demo at a glance

| Stage | What you demonstrate | Evidence to look for |
|---|---|---|
| **Identity** | Keycloak login and API token validation | Authenticated session; trusted OIDC discovery (`8443`, strict TLS+CRL) |
| **Authorization** | User access allowed; admin-only access denied | Expected `200` and `403` (`Admin console` hidden for `local-user`) |
| **Agent + Receipt** | Versioned prompt (`v1`/`v2`) + Answer Receipt | `AP-...` correlation ID, model version, prompt version, tokens, latency |
| **Agent + tool** | Protected read-only `catalog.search` + `POST /api/knowledge/documents` | Tenant-scoped SQL/store result (cross-tenant canary verified) |
| **Human approval** | Separate same-tenant administrator approves | Pending → approved (`204`); replay and self-approval denied |
| **GenUI** | Validated catalog result rendered in the browser | Allowlisted `catalog-results` v1.0 component |
| **Persistence** | Conversation survives actual `5081` API restart (and PostgreSQL `5432`) | Same owner retrieves prior history cleanly |
| **Session end** | Live Keycloak IdP logout and signed-out protection | UI signed out; fresh IdP login required; protected calls rejected |

### End-to-end workflow

The diagram shows the intended demo path. The approval branch is a security gate: the protected operation must not execute until a different, authorized administrator in the same tenant approves it.

```mermaid
flowchart TD
    U["User opens the local app"] --> UI["React application"]
    UI -->|Sign in: PKCE| KC["Keycloak · OIDC"]
    KC -->|Identity token response| UI
    UI -->|Authenticated request| API[".NET API"]
    API --> AUTH{"Validate token, tenant
and explicit permission"}
    AUTH -->|Denied| DENY["401 / 403 response"]
    AUTH -->|Allowed| AGENT["Agent request / orchestration"]
    AGENT --> TOOL["Protected catalog.search"]
    TOOL --> RESULT["Synthetic catalog result"]
    RESULT --> APPROVAL{"Does this operation
require elevated approval?"}
    APPROVAL -->|No| GENUI["Validate versioned GenUI payload"]
    APPROVAL -->|Yes| PENDING["Hold operation pending approval"]
    PENDING --> ADMIN["Separate same-tenant admin"]
    ADMIN --> CHECK{"Different identity,
permission and valid approval?"}
    CHECK -->|No| DENY
    CHECK -->|Yes| EXEC["Execute approved call once"]
    EXEC --> GENUI
    GENUI --> RENDER["Allowlisted React GenUI renderer"]
    RENDER --> HISTORY["Persist conversation + tool outcome"]
    HISTORY --> RESTART["Restart API"]
    RESTART --> RESTORE["Retrieve owner/tenant-scoped history"]
    RESTORE --> LOGOUT["Logout · return to signed-out state"]

    classDef identity fill:#e8f1ff,stroke:#3973b9,color:#17365d
    classDef secure fill:#fff3df,stroke:#bd842b,color:#65420c
    classDef success fill:#e8f5ed,stroke:#43865c,color:#194b2b
    classDef neutral fill:#f1f2f4,stroke:#747b84,color:#30343b
    class KC,AUTH,CHECK identity
    class PENDING,ADMIN,APPROVAL secure
    class RESULT,EXEC,GENUI,RENDER,HISTORY,RESTORE success
    class DENY,RESTART,LOGOUT neutral
```

**Demo order:** identity → authorization → tool execution → approval → GenUI → persistence → logout. Keep the normal-user and administrator browser sessions separate throughout the approval segment.

### Quick navigation

- [Prerequisites and safety](#3-prerequisites-and-safety-checks)
- [Start Keycloak, API and frontend](#4-start-the-local-environment)
- [Demo identities](#5-demo-identities)
- [Step-by-step walkthrough](#6-walkthrough)
- [M6 acceptance checklist](#7-acceptance-checklist)
- [Troubleshooting](#8-troubleshooting)
- [Presentation narrative](#10-demo-presentation-narrative)

---

## 1. What this demo is intended to prove

The target demonstration is a connected, local-first agent workflow:

1. A user authenticates through the local Keycloak OIDC provider.
2. The user submits a request through the React application.
3. The API authenticates and authorizes the request.
4. The agent invokes the protected, read-only synthetic catalog search capability.
5. An operation requiring elevated permission is denied to an ordinary user until approved.
6. A different administrator in the same tenant approves the operation.
7. The application renders the validated, versioned GenUI result.
8. Conversation and tool-outcome history remains available after an API restart.
9. Logout returns the application to a signed-out state.

The `v0.2.2` baseline has been verified end-to-end: M6 live browser walkthrough passed against local Keycloak (`8443`, strict TLS + CRL), rebuilt API (`5081`), and Vite (`5173`), and PostgreSQL (`5432`) + `POST /api/knowledge/documents` + `GET /api/receipts` + `SemanticKernelModelProvider` wire path were verified live against `postgres:17-alpine`.

## 2. Scope and demo limitations

This is a local engineering demonstration, not a production-readiness or compliance demonstration.

- Use synthetic catalog data only. Do not enter customer contracts, confidential business information, or production credentials.
- The configured identity provider is a single local Keycloak issuer. Entra ID and multi-issuer runtime support are not part of this demo.
- The reported MCP path is a limited local JSON-RPC `tools/list` / approval-gated `tools/call` implementation, not a claim of general MCP transport interoperability.
- The reported GenUI implementation is a versioned, allowlisted `catalog-results` renderer, not arbitrary model-generated UI or executable code.
- The reported persistence implementation is bounded local JSON-file storage for a single-process demo, not encrypted, relational, multi-instance or production-grade storage.
- The model provider may be a mock. Do not describe a mock response as proof of live model-provider integration or model-driven tool selection.
- Keep the API and Keycloak bound to loopback. Do not expose either service through a public tunnel, ingress or reverse proxy.

## 3. Prerequisites and safety checks

Before starting:

- Windows PowerShell, Git, .NET 10 SDK, Node.js/npm, Docker Desktop with Compose, and `mkcert` are expected by the repository setup documentation.
- Confirm you are in the intended repository and on the intended feature branch.
- Inspect `git status --short` and preserve all tracked, untracked and ignored local changes.
- Confirm whether the API/frontend/Keycloak services are already running. Reuse them where appropriate; do not launch duplicate processes on occupied ports.
- Confirm the local Keycloak development certificate and trust setup are valid. Never bypass TLS validation.
- Use the existing local demo accounts provisioned by the repository scripts. Set or refresh their temporary passwords interactively; never put passwords in this guide, shell history, logs or source control.

**Important port/configuration note:** The latest Codex implementation report used API port `5081`, while the checked-in Development Setup guide has documented `5080`. Resolve this against the current `web/.env.local`, Vite proxy configuration and actual process listeners before running the app. Do not overwrite ignored local environment files just to match this document.

## 4. Start the local environment

Use the repository's current [Development Setup](../development/setup.md) as the source of truth for certificate creation, Keycloak provisioning and frontend configuration. The following commands reflect the latest reported M2–M5 run, but verify paths, ports and current configuration first.

### 4.1 Keycloak

From the repository root:

```powershell
docker compose ps
docker compose up -d --wait
```

If Docker is unavailable, stop here and resolve the local runtime prerequisite. Do not reset or delete the Keycloak data volume.

Check the local realm discovery endpoint in a browser:

```
https://localhost:8443/realms/agent-platform/.well-known/openid-configuration
```

The document should load with a valid trusted certificate and its `issuer` should exactly match the API's configured issuer. If TLS fails, diagnose the certificate, trust chain, SAN, server listener and port ownership. Do not use an insecure certificate callback, disable validation, or switch to HTTP metadata as a workaround.

### 4.2 API

Use a separate PowerShell terminal. The latest implementation report used:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project .\src\AgentPlatform.Api\AgentPlatform.Api.csproj --configuration Release -- --urls http://127.0.0.1:5081
```

If the current setup/configuration uses a different port, use the verified port consistently in the Vite proxy and health checks. Keep the listener on loopback.

### 4.3 Frontend

Use another terminal:

```powershell
Set-Location .\web
npm.cmd run dev -- --host 127.0.0.1
```

Open:

```
http://127.0.0.1:5173
```

Confirm the frontend can reach the API through its configured local proxy. Check the API health endpoint directly as well:

```
http://127.0.0.1:5081/api/health
```

A health response proves liveness only; it does not prove authentication, tool execution, approval, GenUI or persistence.

## 5. Demo identities

The local provisioning script is documented in [Development Setup](../development/setup.md):

```powershell
./scripts/Initialize-KeycloakUsers.ps1
```

The documented demo identities are:

| Identity | Intended application permissions | Demo purpose |
|---|---|---|
| `local-user` | `agent:user`, `agent:respond` | Normal authenticated user |
| `local-admin` | `agent:user`, `agent:admin`, `agent:respond` | Separate same-tenant approver |

The application authorizes using explicit application permission claims. Keycloak realm roles such as `PlatformUser` and `PlatformAdmin` are not, by themselves, application permissions. Verify the actual configured claims and tenant mapping; do not infer access from a role label.

Use separate browser sessions/profiles if you need to keep the user and admin identities signed in at the same time. Never share access tokens between sessions or users.

## 6. Walkthrough

### Step 1 — Confirm the application is reachable

1. Open `http://127.0.0.1:5173`.
2. Confirm the application shell loads.
3. Confirm the API health check returns successfully.
4. Note the exact frontend and API URLs used.

**Expected evidence:** a loaded application and successful liveness check. This is only the setup gate, not the end-to-end result.

### Step 2 — Sign in as the ordinary user

1. Start from a signed-out browser session.
2. Choose the application's sign-in action.
3. Authenticate as `local-user` using the temporary password set during provisioning.
4. Complete the first-login password change if Keycloak requires it.
5. Return to the application.

**Expected evidence:** the application shows an authenticated state and the API accepts the user's valid identity. Do not copy or display tokens during the demo.

### Step 3 — Demonstrate permission boundaries

Use the application's available access-check UI if present, or the documented frontend workflow:

- The ordinary user should be allowed the user-level operation.
- The ordinary user should be denied the admin-only operation.

The repository setup documentation describes `GET /api/user` as requiring `agent:user` and `GET /api/admin` as requiring `agent:admin`. Use the current endpoint contract if it has changed.

**Expected evidence:** allowed request succeeds; admin-only request returns `403 Forbidden` for the authenticated ordinary user. Missing/invalid credentials should be `401 Unauthorized`, not silently treated as an ordinary user.

### Step 4 — Submit a catalog request

In the agent conversation UI, submit a request that asks for a search of the available synthetic catalog. For example:

> Search the catalog for Acme and show the matching records.

Use this example only if the current synthetic fixture contains Acme records; otherwise choose a value that exists in the fixture.

Observe:

1. The request is accepted from the authenticated user.
2. The API enforces the explicit `agent:respond` permission.
3. The tool input is validated against its constrained schema.
4. The read-only catalog search runs against synthetic data.
5. The result is returned to the UI.

**Expected evidence:** a real protected catalog search result, not merely a generic mock assistant message. Confirm from the API response/logs or test evidence that the catalog tool actually executed. Do not claim model-driven tool selection unless the model is genuinely choosing the tool in this implementation.

### Step 5 — Demonstrate approval is required

Trigger the documented operation that requires an administrative approval. Use the actual UI action or API contract implemented in the current checkout; do not invent an admin operation if the UI does not expose one.

As `local-user`:

1. Initiate the approval-gated call.
2. Confirm that it does not execute before approval.
3. Record the approval/request identifier shown by the application, if one is provided.

**Expected evidence:** the operation is pending approval or denied until an authorized approver acts. The ordinary user must not be able to approve their own request.

### Step 6 — Approve as a separate administrator

1. Open a separate browser profile/session.
2. Sign in as `local-admin`.
3. Locate the pending approval using the implemented approval workflow.
4. Approve it as the separate same-tenant administrator.
5. Return to the original user session and inspect the resulting status.

**Expected evidence:** approval by a different identity in the same tenant permits the approved call. The reported approval design is time-limited (ten minutes) and single-use; verify the actual configured expiry before quoting it in a presentation.

Also verify denial paths during testing, even if not all are shown in the polished demo:

- same caller attempts to approve;
- approver from another tenant;
- expired approval;
- replay of an already consumed approval;
- caller without the required permission.

Each must fail closed.

### Step 7 — Show the GenUI result

Return to the user conversation and inspect the result produced by the approved catalog workflow.

**Expected evidence:** the frontend renders the supported, versioned `catalog-results` component through its allowlisted renderer. The UI should be driven by validated structured data, not arbitrary HTML or executable code.

For a technical audience, explain that unsupported component names, versions or malformed shapes should be rejected rather than rendered.

### Step 8 — Verify conversation history survives an API restart

1. Note the conversation and tool outcome visible in the UI.
2. Stop only the API process with Ctrl+C. Do not stop Keycloak or delete any storage files.
3. Restart the API using the same environment, configuration, data directory and port.
4. Reopen or refresh the conversation using the application's supported history flow.
5. Confirm that the conversation and recorded tool outcome are still available to the same owner and tenant.

**Expected evidence:** history survives the API process restart and remains scoped to the correct owner/tenant. A successful health check alone is not persistence evidence.

Also test that another user or tenant cannot retrieve the conversation by changing an identifier.

### Step 9 — Logout

1. Use the application's logout action.
2. Confirm the application returns to a signed-out state.
3. Attempt a protected operation from that signed-out state.
4. Sign in again and confirm a fresh authenticated session can be established.

**Expected evidence:** the UI clears its authenticated state and protected API calls without a valid token are rejected. Document any remaining Keycloak SSO/session behavior accurately; frontend logout and identity-provider session logout are not necessarily identical.

## 7. Acceptance checklist

Mark a row complete only after observing the behavior in the current local checkout.

- [x] Keycloak starts with the existing local realm and data (`https://localhost:8443`, healthy).
- [x] OIDC discovery succeeds over trusted HTTPS + CRL; issuer matches API configuration.
- [x] Frontend (`127.0.0.1:5173`) and API (`127.0.0.1:5081`) run on verified loopback ports.
- [x] `local-user` can sign in via PKCE.
- [x] User-level permission (`GET /api/user`) succeeds (`200`).
- [x] Admin-only permission (`GET /api/admin`) is denied (`403`) to `local-user`.
- [x] Authenticated user request reaches the actual protected `catalog.search` and emits an Answer Receipt.
- [x] Tool schema validation and authorization are enforced before execution.
- [x] Approval-gated call cannot execute before approval.
- [x] A different same-tenant admin (`local-admin`) can approve (`204 No Content`).
- [x] Same-caller, wrong-tenant, expired, and replay approval attempts are denied (verified in automated + live tests).
- [x] Validated `catalog-results` GenUI v1.0 output renders in the browser.
- [x] Conversation/tool history survives an actual `5081` API process restart (and PostgreSQL `5432` verified live).
- [x] Owner/tenant isolation is verified for history and knowledge search (automated + live PostgreSQL cross-tenant canary).
- [x] Live Keycloak IdP logout and signed-out protected-call rejection are verified.
- [x] API Release build and full API test suite pass (**152/152 passed**, 0 vulnerable NuGet packages).
- [x] Frontend tests (**22/22 passed**) and production Vite build pass.
- [x] Keycloak provisioning Pester 3.x tests (**12/12 passed**) pass in CI.
- [x] `git diff --check`, secret scan, and GitHub Actions CI pass green.

**M6 is complete only when the live authentication/authorization, protected tool execution, separate-admin approval, GenUI rendering, persisted history after API restart, and denial paths have all been exercised.** If any required item is unverified, report M6 as incomplete and name the blocker.

## 8. Troubleshooting

### OIDC discovery fails with a TLS error

- Check Docker/Compose status and Keycloak logs.
- Check which process owns port `8443`.
- Inspect certificate expiry, SAN (including `localhost`), chain and key/certificate pairing without exposing private-key material.
- Confirm the development CA is trusted by Windows and by the browser/.NET process.
- Confirm the API's issuer exactly matches the discovery document's issuer.
- Re-run the repository TLS setup only after inspecting its effects.
- Never disable certificate validation or change the configured issuer to an insecure URL to make the error disappear.

### Login succeeds but the API returns 401

Check the configured audience and explicit identity claim mapping, including subject, tenant and application permissions. Do not paste tokens into chat, logs, tickets or source control.

### API returns 403

Check the exact application permission claim and endpoint policy. Realm roles, groups, `scope` and `scp` do not grant access unless an explicit mapping says so.

### Frontend cannot reach the API

Check the actual API listener port, the Vite proxy target in the ignored local `web/.env.local`, and the browser's network error. Do not print or commit the contents of local environment files.

### History is missing after restart

Confirm the same storage provider, data directory and owner/tenant are in use. Inspect safe diagnostic metadata, not secrets or customer data. Do not delete or recreate local persistence files before preserving evidence.

## 9. Stop the local environment

- Stop the frontend and API terminal processes with Ctrl+C.
- Stop Keycloak while preserving its local data volume:

```powershell
docker compose down
```

**Do not use `docker compose down -v` as routine cleanup.** The `-v` option deletes the named Keycloak data volume and can remove the local realm database.

## 10. Demo presentation narrative

A concise way to explain the flow to a technical audience:

> This is a provider-neutral agent foundation. The browser authenticates through a local OIDC provider, while the API independently enforces identity, tenant and permission boundaries. The agent can invoke a constrained read-only catalog capability. Elevated actions require a separate authorized approver. Tool results are returned as versioned structured UI data and rendered through an allowlisted GenUI registry. Conversation history is stored through a replaceable persistence abstraction. The current implementation is a local engineering slice; its mock provider, synthetic data, limited MCP-style path and local JSON persistence are not production integrations.

Adapt this narrative to the exact behavior demonstrated. Remove or qualify any sentence whose corresponding acceptance check has not passed.

## 11. Evidence to capture for the repository

After a successful run, add only real, non-sensitive evidence:

- screenshots of signed-out and authenticated application states;
- user-level allow and admin-level deny result;
- catalog search result;
- pending and approved workflow states;
- rendered GenUI catalog result;
- conversation history after API restart;
- logout/signed-out state.

Before committing screenshots, inspect them for names, email addresses, tokens, cookies, internal paths, secrets and non-synthetic data. Prefer synthetic demo accounts and records. Do not capture browser developer tools containing authorization headers or tokens.

Record the date, branch/commit, tested ports, test commands/results, and any remaining limitations. Never include passwords, access tokens, private keys or local environment-file contents.
