# Agent Platform Core — Master Implementation Prompt

**Purpose:** Single, version-controlled execution contract for completing the locally runnable Agent Platform Core review build through M6.

**Repository:** `oneInfinityLab/agent-platform-core`  
**Intended working branch:** `feature/milestone-1c-oidc-authentication`  
**Local working directory:** `C:\\Projects\\2026\\Presales Agent\\agent-platform-core`  
**Last incorporated execution report:** First M1D identity-provider-portability increment (test coverage only).

> This document is the authoritative execution prompt. Read it together with the current repository source, ADRs, roadmap and handoff documents. Repository state always takes precedence over historical assumptions in this document.

---

## 1. Mission

Complete the existing Agent Platform Core into one coherent, locally runnable, end-to-end product for engineering review. Continue from the actual repository state through M1D completion and M2–M6. Execute the work continuously in dependency order; do not stop after producing a plan or after one milestone.

The target is a demonstrable local review build, not an unsupported claim of production readiness.

Use **Codex first**. Antigravity is a fallback only if Codex genuinely stalls, fails, or encounters a blocker it cannot resolve safely.

## 2. Latest known baseline — verify before relying on it

The latest supplied Codex report states:

- First M1D increment was **test coverage only**.
- No production code, packages, provider configuration or runtime support changed in that increment.
- Tests were added/extended in `tests/AgentPlatform.Api.Tests/Security/OidcJwtAuthenticationIntegrationTests.cs`.
- Coverage includes single configured issuer enforcement; mapped tenant, issuer, subject and explicit permissions; proof that `roles`, `scope`, `scp` and `groups` alone cannot authorize; and existing synthetic exact issuer/audience rejection and malformed/conflicting identity claim cases.
- `docs/roadmap/milestone-1d-identity-provider-portability.md` was updated with scope, decisions and verification.
- Entra claim mappings, token version/audience, lifetime compatibility and future issuer-profile design remain unresolved.
- No multi-issuer runtime support was added.
- Reported verification: API suite **132 passed, 0 failed, 0 skipped**; API Release build **0 warnings, 0 errors**; `git diff --check` passed.
- NuGet restore was blocked with `NU1301`. Successful tests/build used locally restored packages and isolated output directories. A stale-output run had two diagnostics mismatches; the fresh isolated build/test passed.
- Only the two files above were changed by that increment.
- Existing uncommitted README, roadmap, handoff and validation-checklist changes were preserved.
- Reported branch: `feature/milestone-1c-oidc-authentication`.
- Reported HEAD: `df108e2eb484fd7197072d031a94e132e972b68d`.
- Nothing was staged or committed and no branch/remote operations were performed during that increment.

**These are report-derived historical facts, not a substitute for fresh verification.** The branch, HEAD, current working tree, current tests and actual code must be inspected before continuing. Do not assume the report's HEAD is still current.

## 3. Non-negotiable preservation and security rules

1. Preserve all existing tracked changes, untracked files, local configuration and user data.
2. Never run destructive Git operations: no reset, clean, stash, checkout, branch switch, rebase, force push, or deletion of user work.
3. Do not stage, commit, push, merge, tag or publish from the local Codex session unless the user separately authorizes that exact operation. Saving this prompt to GitHub was separately authorized and has already been handled outside this execution.
4. Never remove, reset or replace Keycloak realm data, users, passwords, Docker volumes, certificates or ignored `.env` files.
5. Never expose secrets in code, logs, tests, docs, reports or source control.
6. Do not weaken authentication, authorization, tenant isolation, validation or network restrictions to make a demo pass.
7. No production credentials, real customer tenants or external identity-provider dependency.
8. No arbitrary shell execution, arbitrary filesystem access, unrestricted network access, generated-code execution or unrestricted MCP trust.
9. Do not label mocks, stubs, scaffolding or simulated integrations as production implementations.
10. If a task is blocked, state the exact blocker, implement safe independent work and continue.

## 4. Architecture and repository boundaries

Preserve the established direction:

- .NET 10 Web API.
- React + TypeScript + Vite frontend.
- Semantic Kernel behind provider-neutral abstractions.
- Pluggable model-provider abstraction.
- Provider-neutral identity and authorization contracts.
- MCP integration boundary.
- Schema-driven GenUI contracts and renderer.
- Provider-neutral persistence abstractions.
- Apache License 2.0.

Maintain the three-repository strategy:

1. **agent-platform-core:** generic, provider-neutral foundation.
2. **OpenUI renderer:** reusable model-agnostic UI framework.
3. **Solutions Advisory enterprise implementation:** Azure, Entra ID, M365, SharePoint, Teams and business-specific integrations.

Do not introduce Azure or Icertis dependencies into the generic core. Do not create unnecessary services, frameworks or infrastructure.

## 5. Continuous implementation sequence

### Layer 0 — Establish the real baseline

- Confirm repository root, branch, HEAD, remotes and complete worktree/index status.
- Record tracked modifications and untracked files before edits.
- Read all relevant ADRs, roadmap, security docs, architecture docs, README, handoff and validation checklist.
- Inspect the latest M1D tests and roadmap increment.
- Run a fresh baseline using isolated output paths where needed to avoid stale build artifacts.
- Record exact commands and outcomes.
- Preserve all user changes.

### Layer 1 — Finish M1D identity-provider portability

The first increment added tests only. Do not mistake this for full M1D completion.

- Review the current identity abstraction and tests.
- Confirm single-issuer enforcement and provider-neutral identity mapping.
- Preserve issuer + subject as stable identity; validate tenant mapping.
- Keep explicit permission allowlists.
- Prove roles, groups, OAuth scopes and `scp` do not independently grant application permissions.
- Keep authorization deny-by-default and tenant/resource isolation.
- Verify malformed, missing and conflicting claims at the actual trusted authentication boundary. Do not claim detection of distinctions already collapsed by the selected JWT handler.
- Document exact limitations of the selected IdentityModel/JWT processing pipeline.
- Assess Entra compatibility synthetically: token version, issuer, subject, tenant ID, audience, signing keys, `scp` versus `roles`, permission mapping and token lifetime.
- Do not introduce real Entra credentials, a real tenant, or multi-issuer runtime support without a separately approved design.
- Resolve outstanding Entra mapping, token version/audience, lifetime compatibility and issuer-profile decisions as documented decisions or explicit deferred items—not guesses.
- Preserve loopback-only binding and all existing accepted OIDC/JWT security controls.
- Confirm local Keycloak user/admin authentication and authorization flows remain functional.
- Keep authentication configuration fail-closed and immutable after startup unless an accepted ADR explicitly changes that.

### Layer 2 — M2: Actual read-only tool execution

Implement an actual tool lifecycle:

- Tool metadata, registry, registration and discovery.
- Strict JSON Schema input validation.
- Execution engine and bounded outputs.
- Read-only tool(s) that perform real local work.
- Authorization before tool discovery where needed and always before execution.
- Tenant and resource isolation.
- Timeouts, cancellation, error normalization and audit events.
- Tests for unauthorized, malformed, cross-tenant, timeout and failure paths.

No arbitrary command execution, unrestricted filesystem/network access or write-capable tools. Only explicitly registered, allowlisted and authorized tools may run.

### Layer 3 — M3: MCP and approvals

Implement:

- MCP client/integration abstraction.
- Local synthetic MCP server for development and automated tests.
- Tool discovery and normalization into the platform registry.
- Validated invocation and response handling.
- Trust/allowlist boundary for MCP servers.
- Authorization before approval and execution.
- Approval/consent state flow where required.
- Audit trail, timeouts, failures and execution status.

Do not trust arbitrary remote MCP servers or permit MCP to bypass platform authorization. Demonstrate a local MCP tool discovery and authorized invocation.

### Layer 4 — M4: Dynamic GenUI

Implement:

- Versioned, validated UI response schemas.
- Explicit component registry/allowlist.
- Dynamic React renderer.
- Cards, tables, forms, interactive inputs and charts/visualizations.
- Loading, validation, empty and error states.
- Safe UI actions connected to authorized backend operations.
- Streaming where practical and compatible with the current design.

Never execute model-generated JavaScript, `eval`, arbitrary HTML or generated code. Keep the renderer reusable and separable for the future OpenUI repository.

### Layer 5 — M5: Persistence and operations

Implement:

- Provider-neutral persistence contracts.
- A durable local database suitable for the developer workflow.
- Conversation and message history.
- Agent and tool execution history.
- Schema migrations/initialization.
- Configuration management without secrets in source control.
- Structured logs and correlation.
- Health/readiness endpoints with no sensitive operational disclosure.
- Metrics/tracing where practical.
- CI build/test workflows.
- Docker/local development support.
- Persistence, recovery and restart tests.

Data must survive application restart. Do not introduce infrastructure disproportionate to a local review build.

### Layer 6 — M6: Integrated local end-to-end workflow

The complete application should support this real flow:

1. Start dependencies and application locally.
2. Authenticate using the existing Keycloak setup.
3. Open the React application.
4. Start a conversation and submit a request.
5. Execute the orchestration path through the provider abstraction.
6. Discover and show only permitted tools.
7. Request approval when required.
8. Invoke an authorized read-only tool.
9. Validate and return its structured result.
10. Produce an agent response.
11. Render a dynamic GenUI response.
12. Persist conversation, messages and execution history.
13. Retrieve prior conversations.
14. Restart the application and verify history remains.
15. Demonstrate denied access and tenant/resource isolation.
16. Verify relevant audit events.

A mock model provider is acceptable for local demonstration only if clearly labelled. It must still exercise the real orchestration, authorization, tool execution, persistence and rendering paths. Do not simulate successful tool execution.

## 6. Local developer experience

Make the workflow straightforward on Windows.

Provide a documented startup path, preferably a PowerShell script such as `scripts/dev.ps1`, that starts required local components without deleting or resetting existing state.

Document:

- Prerequisites and versions.
- Start/stop commands.
- Application URLs and ports.
- Keycloak dependency and existing local-user/admin login flow.
- Database initialization.
- Health checks.
- Test/build commands.
- Troubleshooting and safe recovery.

Do not silently change ports, Keycloak realm/client settings or existing local credentials.

## 7. Verification requirements

Run relevant checks after each layer and the full suite at the end:

- Backend unit and integration tests.
- Authentication, authorization and tenant-isolation tests.
- Tool security and execution tests.
- MCP discovery/invocation/approval tests.
- GenUI contract and renderer tests.
- Persistence and restart tests.
- Frontend tests and production build.
- Backend Release build.
- Keycloak provisioning tests.
- `git diff --check`.
- Secret/dependency/architecture checks appropriate to the repository.

For every command, report the exact command and actual result. Distinguish a successful `--no-restore` run using cached packages from a successful fresh NuGet restore. If restore fails with `NU1301`, report it as an environment/network limitation; do not imply a clean restore was verified. Use isolated output directories when stale binaries/assets could contaminate results.

Never delete failing tests, weaken assertions or hide warnings merely to obtain a green result.

## 8. Documentation and execution log

Keep docs aligned with implementation. Update:

- Root README and local setup instructions.
- Architecture overview.
- Roadmap and milestone status.
- Relevant ADRs.
- Security model and threat boundaries.
- Identity-provider compatibility assessment.
- Tool execution design.
- MCP trust and approval flow.
- GenUI schema/component documentation.
- Persistence design.
- Developer handoff.
- Known limitations and production-readiness gaps.

Maintain a concise execution log with completed layers, decisions, tests, blockers and a continuation checkpoint.

## 9. Work discipline

For each layer:

1. Inspect current implementation and relevant decisions.
2. Implement the smallest coherent change.
3. Add/update tests.
4. Run focused tests/build.
5. Fix regressions.
6. Update documentation.
7. Review the diff, ensure no unrelated user changes were altered, and run `git diff --check`.
8. Continue to the next layer without routine approval pauses.

Do not stop at planning, scaffolding or documentation. Do not rebuild already working functionality without evidence it needs changing. Prefer integration and verification over disconnected feature stubs.

If a genuine blocker prevents one layer, record it precisely and continue with independent work. If context or execution limits are reached, leave a precise checkpoint identifying completed work, remaining work, exact commands and known failures.

## 10. Final acceptance report

Report:

### Repository state
- Actual root, branch and starting/ending HEAD.
- Starting and ending worktree/index status.
- Changed files and preservation of pre-existing changes.
- No Git history operations unless separately authorized.

### Milestone classification
For M1D, M2, M3, M4, M5 and M6 classify each item as:
- Implemented and verified.
- Partially implemented.
- Mocked/simulated.
- Deferred.
- Blocked.

### Verification evidence
- Exact commands and pass/fail/skip counts.
- Build warnings/errors.
- Restore/network limitations.
- Security and isolation tests.
- Browser/local end-to-end verification actually performed.

### Local runbook
- Prerequisites.
- Exact startup and shutdown commands.
- URLs.
- Login flow using existing local test users without printing passwords.
- End-to-end demonstration steps.

### Gaps and readiness
- Outstanding implementation.
- Security limitations.
- Provider limitations.
- Operational and production-readiness gaps.
- Items not verified.

Do not claim M6 complete unless the end-to-end flow has actually been exercised. Do not claim production readiness based on a local demonstration.

---

## Definition of success

I can open the repository on Windows, start the system using documented instructions, authenticate with Keycloak, submit an agent request, discover and execute an authorized read-only tool (including the local MCP path), see a dynamically rendered GenUI response, and retrieve persisted conversation history after restarting the application.

**Start by inspecting the actual repository state and the latest M1D increment. Then execute the remaining implementation continuously through M6. Do not return only a plan.**
