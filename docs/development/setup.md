# Development Setup

## Current status

The repository contains a React + TypeScript + Vite frontend and .NET 10 API. The API keeps its explicit `RejectAll` default when no `Authentication:Oidc` section is configured. A development-only Keycloak realm, standard JwtBearer configuration profile, PKCE frontend login, protected user/admin endpoints, and authenticated mock-agent flow are included for local evaluation. User-confirmed browser screenshots verify fresh login, API connectivity, expected user/admin authorization, and permitted mock-agent requests for both demo accounts. Independent Compose/container verification and logout/post-logout rejection remain pending. Docker, Node.js, and npm were unavailable in the earlier automated-check environment. Do not treat this setup as production identity configuration.

Resource ownership remains synthetic and in-memory. `/api/health` is public and returns liveness only. The API listener remains loopback-only; local Vite proxying is not production reverse-proxy support. The current authenticated demo includes one schema-validated read-only synthetic catalog tool and a local approval-gated MCP JSON-RPC subset; no arbitrary or write-capable tools are available.

## Prerequisites

- Git.
- .NET 10 SDK.
- Node.js 20.19+ or 22.12+ and npm.
- Docker Desktop with Docker Compose.
- `mkcert` installed; the TLS setup script installs its local development CA into the current user trust store.

Do not disable certificate validation or set `RequireHttpsMetadata=false`. The local browser and .NET process must trust the generated development CA.

## Configure local HTTPS for Keycloak

From the repository root in PowerShell:

```powershell
Copy-Item .env.example .env
notepad .env
```

Replace `KEYCLOAK_BOOTSTRAP_ADMIN_PASSWORD` with a unique local-only password. Do not commit `.env`. Create and trust the `localhost` development certificate:

```powershell
./scripts/Setup-KeycloakTls.ps1
```

This requires `mkcert`. It creates `keycloak/certs/server.crt.pem` and `server.key.pem`, which are ignored by Git. Verify the certificate/trust installation completes before starting Keycloak.

Start the official Keycloak container using development mode, HTTPS, persistent local data, and the imported realm:

```powershell
docker compose up -d --wait
docker compose ps
```

The local issuer and discovery document are:

- Keycloak console: `https://localhost:8443/`
- Realm issuer: `https://localhost:8443/realms/agent-platform`
- OIDC discovery: `https://localhost:8443/realms/agent-platform/.well-known/openid-configuration`
- Readiness: `https://localhost:9000/health/ready` from inside the container management network; Compose checks the management listener internally.

The realm import configures the public `agent-platform-web` client for Authorization Code + PKCE S256, exact local redirect and web origins, an `agent-platform-api` audience mapper, a `tenant_id` claim mapper, and an explicit `app_permissions` user-attribute mapper. Realm roles `PlatformAdmin` and `PlatformUser` are identity-provider roles only; roles do not become application permissions automatically.

Create or refresh the local demo accounts and set temporary passwords interactively:

```powershell
./scripts/Initialize-KeycloakUsers.ps1
```

The script configures `local-admin` with `PlatformAdmin` and the explicit `agent:user`, `agent:admin`, and `agent:respond` application permission values. It configures `local-user` with `PlatformUser` and `agent:user` plus `agent:respond`. Each account must change its password at first login. The permission claim comes from the separate `app_permissions` user attribute, not from the realm roles. The bootstrap admin account is for local realm setup only.

Keycloak Compose uses `start-dev`; it is strictly for local development. It binds only to `127.0.0.1` on the configurable `KEYCLOAK_HTTPS_PORT` (default `8443`). The image is pinned in `compose.yaml`; update it deliberately and retest the realm import before changing the pin. `docker compose down` stops the service and preserves its named data volume. `docker compose down -v` deletes the local realm database and is destructive.

## Run the API and frontend

In one PowerShell terminal, select the local-only issuer configuration profile and start the API on loopback:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "KeycloakLocal"
dotnet run --project src/AgentPlatform.Api/AgentPlatform.Api.csproj -- --urls http://127.0.0.1:5080
```

`appsettings.KeycloakLocal.json` contains only the local HTTPS issuer, audience, explicit claim names, allowlisted app permissions, and loopback CORS origin. It contains no client secret. The normal/default environment still rejects all credentials when no OIDC section is supplied. The API validates issuer, audience, signature, expiry, not-before, and RS256 using standard ASP.NET Core JwtBearer/OIDC discovery, with 60 seconds of clock skew. Its OIDC configuration is immutable after startup. The same-origin HTTPS metadata/JWKS restriction and unconditional loopback listener remain in force.

In another terminal:

```powershell
Copy-Item web/.env.example web/.env.local
cd web
npm install
npm run dev
```

Open `http://127.0.0.1:5173`. The configured callback is `/auth/callback`. Use the `local-user` and `local-admin` accounts created above. The frontend uses Authorization Code + PKCE; no client secret is present. OIDC state needed across the redirect is held in `sessionStorage`; access and ID tokens are held in memory and are not intentionally persisted. Refresh the page to sign in again after in-memory state is lost. Expired tokens return the user to the signed-out UI; silent refresh is not enabled in this local slice.

After sign-in, use “Check user access” and “Check admin access” to demonstrate explicit permissions, send an authenticated request to the mock agent, and use “Search platform catalog” to execute the single read-only demo tool. The API rechecks authorization before model or tool invocation. A regular user receives `200` from `/api/user`, `403` from `/api/admin`, and can use the agent/tool routes; an admin receives `200` from both protected access endpoints. Conversation turns are persisted by default to `%LOCALAPPDATA%\AgentPlatformCore\conversations.json`; this local JSON provider is single-process demo storage and is not encrypted, backed up, or intended for sensitive data. The MCP endpoint is a small local JSON-RPC subset: a request must be approved by a different same-tenant administrator before its one-time call can run.

The Vite server proxies `/api` to `http://127.0.0.1:5080`; this is only a local development convenience. The API CORS policy accepts exactly the configured loopback frontend origin (default `http://127.0.0.1:5173`). Do not publish the API or Keycloak through a proxy, port mapping, or public ingress.

## Stop local services

Stop the Keycloak container and keep local realm data:

```powershell
docker compose down
```

Stop only the frontend/API terminal processes with Ctrl+C. To deliberately delete the local Keycloak database and realm, use `docker compose down -v` only when you intend to reset this local demo.

## Token and authorization checks

Use the frontend to obtain an access token through the normal browser login. Do not paste tokens into shells, logs, tickets, or source control. The API test project uses synthetic signed tokens and simulated HTTPS metadata/JWKS; it does not use Keycloak-issued tokens. Actual Keycloak token validation and browser login must still be exercised manually once Docker and Node/npm are available.

Protected endpoints:

- `GET /api/user` requires the exact application permission `agent:user`.
- `GET /api/admin` requires the exact application permission `agent:admin`.
- `POST /api/agent/responses` requires `agent:respond`, then checks resource ownership and tenant scope before model invocation.
- `GET /api/health` is anonymous and returns only `{"status":"ok"}`.

An authenticated user with no matching permission receives `403`; missing or invalid tokens receive `401`. Unknown permissions, roles, groups, `scope`, and `scp` grant no access unless the deployment's explicit map allows an exact permission claim value. The included local mapping does not expand roles/groups/scopes.

## Existing verification commands

```powershell
dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release
dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release
cd web
npm run build
```

The backend can be tested without Keycloak or Docker using the synthetic HTTPS OIDC/JWKS integration fixture. Local Compose validation and the actual Keycloak browser/API smoke test need Docker and Node/npm.

## Troubleshooting

- **Compose cannot start:** confirm Docker Desktop is running, `.env` contains a non-placeholder bootstrap password, and `keycloak/certs/server.crt.pem` plus `server.key.pem` exist.
- **Browser certificate warning:** rerun `./scripts/Setup-KeycloakTls.ps1`, restart the browser, and verify `mkcert -CAROOT` certificate is trusted by the current user. Do not bypass certificate checks.
- **API metadata error:** check the realm discovery URL, exact issuer string, HTTPS certificate trust in the OS/.NET process, API audience, and that the API is running with `ASPNETCORE_ENVIRONMENT=KeycloakLocal`.
- **401 after login:** ensure the access token has `aud` containing `agent-platform-api`, `sub`, `tenant_id`, and `app_permissions`; check that a complete token is being sent to the API. Do not decode it in application code to make authorization decisions.
- **403:** check the exact `app_permissions` user attribute and explicit app permission mapping. Realm roles alone are not permissions.
- **Callback error:** verify the Vite origin exactly matches the Keycloak redirect and web-origin values, then clear only the browser's local OIDC session data and try again.

## Replacing Keycloak

Keycloak is only the local OIDC provider. Replace it by configuring a single fixed HTTPS issuer, API audience, issuer-specific subject/tenant/permission claim names, and an explicit exact permission map. Preserve `(issuer, subject)` identity and provider-neutral application authorization. Do not add provider SDK types or role/group expansion to application contracts. Entra ID or another provider requires a separate deployment-specific configuration and validation exercise; this repository does not mandate a provider.

## Semantic Kernel adapter

`SemanticKernelModelProvider` adapts an `IChatCompletionService` to the provider-neutral `IModelProvider` contract. The host must provide and configure its chosen Semantic Kernel chat completion connector, then register `SemanticKernelModelProvider` as `IModelProvider`. The core repository does not select a model vendor or include a connector. The sample API continues to register `MockModelProvider` by default.

Do not expose Semantic Kernel types in public request/response contracts. Keep provider credentials in user secrets or ignored local environment files.

## Local development principles

- Use synthetic data only.
- Keep secrets in user secrets or ignored local environment files.
- Do not commit local configuration, tokens, logs, prompts, or customer documents.
- Start with mock adapters so tests run without external provider access.
- Review the architecture and security baseline before adding provider or tool integrations.

## Runtime support

The backend targets .NET 10 LTS, supported through November 2028. See [ADR-0007](../decisions/0007-upgrade-to-dotnet-10.md) for the decision.

## Next implementation boundaries

- Keep Semantic Kernel behind a replaceable orchestration abstraction.
- Add MCP only at the tool integration boundary, with explicit authorization.
- Keep the core provider-neutral and avoid Azure-specific core dependencies.
- Build the custom schema-driven GenUI contract and renderer; do not add an OpenUI dependency here.
- Keep future OpenUI and Solutions Advisory work in separate repositories.

## Current local verification (2026-12-05)

- `http://127.0.0.1:5081/api/health` returned HTTP 200.
- `http://127.0.0.1:5173/api/health` returned HTTP 200 through the Vite proxy.
- A TCP connection to `127.0.0.1:8443` succeeded, but the TLS handshake for OIDC discovery failed in Windows Schannel with `SEC_E_NO_CREDENTIALS`. TLS validation was not bypassed; OIDC discovery and live login are therefore not verified in this run.
- Docker CLI is unavailable. No live browser automation was completed because the Windows automation Node kernel could not initialize its assets. Automated API tests use an ephemeral synthetic OIDC issuer.
- To run the API on the current demo port, set `ASPNETCORE_ENVIRONMENT=KeycloakLocal` and start the Release API with `--urls http://127.0.0.1:5081`. Start Vite from `web` with the existing ignored `web/.env.local` and run `npm.cmd run dev -- --host 127.0.0.1`; that local file must keep `VITE_API_PROXY_TARGET=http://127.0.0.1:5081`. Do not print or commit local environment files.