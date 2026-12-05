# Agent Platform Core — M6 Finalization Handoff

Use this prompt in Claude, Antigravity, or another coding agent with access to the repository and local Windows environment.

## Repository and verified starting state

Repository: `C:\Projects\2026\Presales Agent\agent-platform-core`

Repository: `oneInfinityLab/agent-platform-core`

At handoff preparation on 2026-12-05:

- Current branch: `feature/milestone-1c-oidc-authentication`
- HEAD: `6dabffc6c614b4d65350e585b14f0711e336da57`
- Worktree: clean
- Tracking: four commits ahead of `origin/feature/milestone-1c-oidc-authentication`
- Local branch `feature/hybrid-ux-m6-demo` points to the same HEAD.

Recheck the actual repository root, branch, HEAD, tracking state, worktree, and running services before acting. The status above is a baseline, not a substitute for fresh checks.

## Handoff-document discrepancy

The earlier ChatGPT prompt referenced `docs/implementation/M6-AGENT-HANDOFF.md` and `docs/implementation/MASTER-IMPLEMENTATION-PROMPT.md`. They were absent from the checked-out branch and local Git history when checked on 2026-12-05. This file now supplies the M6 handoff. Do not invent the contents of the missing master prompt. If it becomes available, inspect it and reconcile it with this handoff and the repository's current implementation before relying on it.

The available `docs/development/codex-handoff.md` contains stale statements that the branch remained at `df108e2` with uncommitted work. The actual local state is the clean `6dabffc` HEAD above. Preserve the historical execution details, but correct stale current-state statements when updating documentation.

## Existing work and latest recorded verification

Do not rebuild completed M1D–M5 or recreate the four existing local commits. The four local commits ahead of origin are:

- `5be2131` — `feat(api): add authorized tool and conversation workflows`
- `e2a02cf` — `feat(web): add hybrid workspace and admin console`
- `d083df0` — `test(dev): preserve Keycloak demo user state`
- `6dabffc` — `docs: document local hybrid demo status`

The latest repository handoff records these results (recorded results, not tests rerun during this handoff): API Release tests 142 passed, frontend tests 21 passed, frontend production build succeeded, API Release build succeeded with 0 warnings/errors, and Keycloak provisioning Pester tests 12 passed. .NET verification used `--no-restore`; do not imply a fresh NuGet restore succeeded.

Implemented local-demo capabilities include synthetic catalog search, a limited approval-gated local MCP-style JSON-RPC subset, one versioned schema-driven GenUI component, and owner/tenant-scoped JSON conversation history. Tool/approval behavior is bounded and local; this does not establish a general MCP client, production storage, or production readiness.

## Explicit authorization: local Keycloak certificate remediation

I explicitly authorize preparing and installing a revocation-capable local development CA/server certificate, making the required **current-user Windows trust-store** change, and updating the local Keycloak certificate configuration to resolve Windows TLS/OIDC discovery failures.

This authorization is limited to the local development environment and the steps below. It does not authorize weakening TLS, changing machine-wide trust, deleting or resetting Keycloak data, or modifying unrelated local configuration.

Mandatory safeguards:

1. Inspect the actual Keycloak certificate, mounts/configuration, existing certificate files, CA material, containers, and running services first.
2. Preserve existing certificates, keys, configuration, and Keycloak data. Back up relevant files outside tracked source and protect private keys. Never display, log, commit, or report private key contents.
3. Design a complete chain with a SAN for the exact API-to-Keycloak hostname, server-authentication EKU, and a reachable CRL or OCSP endpoint.
4. Before switching the active certificate, verify that the revocation endpoint is reachable and returns usable status information. If any prerequisite fails, stop before switching and report the blocker.
5. Install only the necessary CA certificate into the current user's trust store. Do not alter machine-wide trust.
6. Restart only services necessary for the certificate change. Preserve Keycloak containers, volumes, users, realms, and database data.
7. Keep certificate validation and revocation checking enabled throughout. No permissive callbacks, validation bypasses, or disabled revocation checks.

## Current M6 blockers from the latest handoff

- Windows Schannel OIDC discovery failed with `SEC_E_NO_CREDENTIALS`; a curl revocation-check failure was also reported. Keycloak TCP port 8443 was reachable. No certificate, trust-store, Keycloak, or environment change had yet been made.
- Docker CLI was unavailable in the prior session; check current availability rather than assuming it remains unavailable.
- Browser automation failed to initialize. No live user/admin login, separate-admin approval, browser GenUI rendering, live logout, or authenticated history-after-API-restart journey was verified.
- The API process on port 5081 was deliberately left running and was not restarted. Do not terminate or disturb the API on port 5080. Recheck listeners and processes before any restart.
- A Pester 3.4.0 failure at a tenant-protection `Should Throw` assertion was reported for investigation. Determine whether it is a Pester-version compatibility issue or a real provisioning defect; make only a justified minimal fix.

Do not claim M6 completion based on automated tests alone. M6 requires a working connected local demonstration with live authentication, authorized catalog search, separate-admin approval, GenUI rendering, and conversation persistence across an actual API restart.

## Execution plan

1. Inspect current Git/service state, the current handoff, relevant source/tests/configuration, existing Keycloak certificate setup, and local backups. Identify changes that predate this handoff; preserve them. The current baseline is clean with four already-created local commits, so do not create a redundant commit.
2. Diagnose Windows TLS and revocation failures. Execute the authorized certificate remediation above only after verifying all preconditions. Never fall back to weaker validation.
3. Reproduce the Pester 3.4.0 discrepancy. Fix only a demonstrated defect and add/adjust focused regression coverage.
4. Run relevant API, frontend, and provisioning tests/builds after any corresponding code changes. Report exact commands and outcomes; distinguish cached/no-restore builds from successful package restore.
5. Once strict OIDC discovery works, start/restart only the required API instance on port 5081. Confirm the runtime authentication profile and anonymous health/protected-route behavior.
6. Use browser automation if available. Verify with `local-user` and `local-admin`: login, expected endpoint permissions, protected catalog search, distinct-admin approval and subsequent execution, GenUI rendering, logout/session behavior, and persistence after an actual API process restart. Never request, capture, log, or reproduce passwords, tokens, private keys, or browser storage.
7. If browser automation remains unavailable, complete safe API-level checks and provide exact manual browser steps. Mark live checks pending; do not call M6 complete.
8. Update `docs/development/codex-handoff.md` and relevant M6 validation documentation with verified evidence. Preserve history and clearly separate implemented, automated-tested, live-verified, mocked, blocked, and deferred items.
9. Review the final diff for accidental secrets, local environment files, certificates, generated artifacts, and unrelated changes. Report final Git status.

## Project and security constraints

- Preserve the provider-neutral core, `RejectAll` default, strict issuer/audience/signature validation, RS256-only policy, explicit permission allowlists, issuer-qualified subject identity, tenant scoping, and loopback-only API binding.
- Do not add Entra packages/configuration/credentials, multi-issuer runtime support, Azure dependencies, OpenUI, production identity configuration, or unrelated features.
- Keep tool/MCP execution within the existing explicitly authorized, bounded demo design. Do not weaken authorization or tenant checks.
- Do not reset passwords, recreate realms, delete Docker volumes, or change accounts except through already-documented safe provisioning behavior.
- Do not switch branches, reset, clean, stash, stage, commit, amend, rebase, push, merge, or create a PR/release. The four existing local commits must remain untouched.

## Completion report

Report the exact starting and ending Git state; certificate/CA and revocation design without secrets; current-user trust-store and Keycloak configuration changes; backup locations; exact TLS/OIDC and test commands/results; live browser results for each account and workflow; documentation changes; and all blockers/deferred checks. Clearly state whether M6 actually works end to end. Leave the work uncommitted and local.
