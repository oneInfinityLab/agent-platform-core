# Agent Platform Core — Hybrid UX Scope & Implementation Plan

**Product direction:** Hybrid Agent Workspace + Developer/Admin Console  
**Visual direction:** Modern enterprise  
**Branch target:** `feature/milestone-1c-oidc-authentication`  
**Status:** Approved product direction; implementation plan, not evidence of completed UI.

## 1. Product outcome

Deliver one coherent local-first enterprise agent application with two role-aware experiences backed by the existing Agent Platform Core runtime:

1. **Agent Workspace** — the default user experience for starting conversations, invoking permitted agent capabilities, viewing structured results, tracking tool execution, and revisiting history.
2. **Developer & Admin Console** — a governed operational surface for inspecting available tools, reviewing execution traces and policy outcomes, managing approval requests, and understanding identity/permission boundaries.

These are two areas of one application, not two applications and not two agent runtimes. They share the existing React app, API, Keycloak/OIDC identity, authorization model, orchestration, tool registry, approval implementation, GenUI contract, and persistence abstractions.

The immediate success criterion is a usable browser workflow, not additional infrastructure or another collection of disconnected endpoints.

## 2. UX principles

- **Workspace first:** after sign-in, land in the Agent Workspace, not a diagnostic form or API test shell.
- **Progressive disclosure:** ordinary users see conversation and relevant execution status; developers/admins can open technical details when authorized.
- **Explain execution:** distinguish queued, running, completed, awaiting approval, denied, and failed. Never present a mock response as a real tool/model result.
- **Security is visible:** show the signed-in identity and role/permission context safely; do not expose tokens, secrets, private claims, or raw credentials.
- **Least privilege:** navigation visibility is a convenience only. API authorization remains authoritative. Hiding a button never substitutes for server-side permission checks.
- **Structured output:** render only supported, validated GenUI contracts through the existing allowlisted renderer.
- **Honest capability labels:** identify mock model responses, synthetic catalog data, limited MCP-style support, and demo-only local JSON persistence accurately.
- **Accessible and responsive:** keyboard-operable navigation, visible focus, semantic controls, readable contrast, and layouts usable at laptop and smaller widths.
- **Reuse before rebuild:** inspect existing React components, API contracts, state handling, tests, and CSS before adding abstractions or dependencies.

## 3. Information architecture

### Shared application shell

- Header: product mark/name, environment indicator (Local), current user identity, account menu, sign out.
- Primary navigation: Workspace, Tools, Approvals (permission-gated), History, Console (permission-gated).
- Main content region with page title, concise contextual description, loading/empty/error states.
- Consistent notification/error treatment with correlation/diagnostic reference and safe copy-diagnostics action where supported.
- No secrets or bearer tokens in the UI, logs, screenshots, or diagnostic copy.

### A. Agent Workspace (default)

**Route concept:** `/workspace` (confirm existing router and route conventions before implementation).

- Conversation list: recent conversations, new conversation, selected conversation, empty state.
- Conversation canvas: user messages, assistant responses, structured GenUI result cards.
- Composer: multiline input, send action, disabled/loading state, clear error feedback.
- Execution activity: concise steps such as Request received → Permission checked → Tool selected/invoked → Result validated → Response rendered.
- Tool activity disclosure: tool name, safe input summary, duration/status and result summary; never show credentials or sensitive raw payloads.
- Approval handoff: clear pending approval state and request reference, with an explanation that a separate authorized administrator must approve.
- History: reopen persisted conversations; indicate when history is unavailable or storage is demo-only.

**First useful user journey:** sign in as `local-user`, start a conversation, ask for a synthetic catalog search, see a real `catalog.search` execution and structured `catalog-results` output, then reopen that conversation.

### B. Tools

**Purpose:** explain which capabilities the current identity can discover/use and what each capability does.

- Tool catalogue sourced from the existing tool registry / implemented discovery path.
- Tool name, description, input schema summary, required permission, read-only/mutating classification if supported by metadata, and availability.
- Clearly distinguish implemented tools from examples, mocks, and future integrations.
- Do not add a second tool registry in the frontend or invent metadata that the backend does not expose.
- If the current API does not expose a safe list endpoint, display only grounded capabilities from existing contracts or mark the UI as not yet wired; do not fabricate live state.

### C. Approvals

**Purpose:** let a permitted administrator review and act on approval requests through the existing approval service.

- Pending, approved, rejected/expired states only where supported by backend behavior.
- Request summary, requester identity (safe display value), tenant boundary, requested tool/action, created/expiry time if actually available, and reason/context.
- Approve/reject controls only if the backend currently supports those operations. Do not invent a reject endpoint.
- Enforce and explain separate-identity and same-tenant requirements.
- Show result and prevent misleading repeat actions after single-use approval.
- Ordinary users may see their own request status if supported, but cannot approve.
- Do not create a frontend-only approval state or bypass the backend approval gate.

### D. History

- List and reopen conversations using existing owner/tenant-scoped history APIs.
- Display timestamps, titles/previews, and tool outcomes only when the API provides them.
- Empty, loading, unavailable, and access-denied states.
- Preserve owner/tenant scoping. Never fetch another user's conversation by guessing identifiers.
- Validate that history survives an API process restart with the same configured storage location.

### E. Developer & Admin Console

**Purpose:** expose safe operational visibility without turning the user workspace into a debug screen.

Suggested sections:
- **Overview:** API health, configured provider labels, runtime/environment status and capability availability. Only display facts from real health/config endpoints; do not expose environment variables or secrets.
- **Tool Registry:** tool metadata, schemas and permission requirements from the existing registry.
- **Executions / Activity:** correlation ID, operation, status, timing and safe diagnostic summary from existing telemetry or API responses. Do not add a new event pipeline for the first pass.
- **Identity & Access:** current identity summary and safe permission decisions; no raw token viewer.
- **Approvals:** same approval experience as the Approvals area, with admin-specific context.
- **Configuration:** read-only view of non-secret effective configuration only if an existing safe endpoint provides it. No secret editing in this milestone.

Console visibility is role-aware, but every privileged API action remains protected by server-side policy.

## 4. Visual system

Use a restrained modern enterprise visual language:

- Neutral/light application canvas, white or subtly tinted surfaces, clear typography and consistent spacing.
- One restrained primary accent for actions; semantic status colors reserved for success, warning, pending and error.
- Clear page hierarchy and compact metadata; avoid oversized empty cards and decorative dashboards.
- Persistent left navigation on desktop; collapsible navigation on smaller screens.
- Conversation area should be the visual focus in Workspace, with execution details secondary and expandable.
- Consistent components: buttons, form controls, badges/status chips, cards, tabs, tables, empty states, skeletons, alerts, confirmation dialogs.
- Respect the existing design tokens and component conventions if present. Do not add a UI framework or icon package before inspecting current dependencies.

## 5. Existing backend capability mapping

Treat this as the intended mapping based on the current implementation reports; Codex must verify actual source contracts and route names before wiring the UI.

| UX capability | Existing platform capability to reuse | Required proof |
|---|---|---|
| Sign-in/session | Keycloak OIDC / current React auth integration | Real login, current identity, logout |
| Permission-aware access | JWT validation, tenant mapping, explicit permission policies | User/admin positive and negative tests |
| Conversation request | Existing agent request/orchestration path | Browser request reaches real API path |
| Catalog search | Protected read-only `catalog.search` | Actual tool invocation and result |
| Tool catalogue | Existing tool metadata registry / local tools discovery | UI reflects real registry data |
| Approval | Existing local JSON-RPC approval-gated `tools/call` path | Separate same-tenant admin, single-use, fail-closed |
| Structured output | Versioned `catalog-results` contract and allowlisted React renderer | Valid result renders; invalid payload rejected |
| Conversation history | Existing owner/tenant-scoped persistence and history endpoints | History survives API restart |
| Operational status | Existing health/diagnostic/logging surfaces | Safe status; no secrets |

Do not invent endpoints, payload fields, statuses, permissions, or capabilities. First trace current frontend calls and backend route/DTO contracts. If a desired view lacks a backend read surface, document the exact gap and propose the smallest additive, read-only contract only when necessary.

## 6. Implementation sequence

### Phase 0 — Reality check and UX baseline (no feature coding until complete)

1. Inspect actual branch, HEAD, worktree, and preserve every existing change.
2. Read current `web/src/App.tsx`, frontend entry point, styles, package dependencies, router/auth implementation and tests.
3. Trace the current screenshot's Send authenticated request action end-to-end: frontend handler → API route → auth policy → orchestration → response/error rendering.
4. Inspect actual API endpoints/DTOs and service registrations for agent requests, tools, approvals, GenUI, history, health and diagnostics.
5. Reproduce the reported 403 using the current browser session and correlation ID if logs are still available. Verify whether browser identity is `local-admin`, and inspect effective permission mapping without exposing tokens.
6. Produce a short route/API/component inventory and identify reusable components versus true gaps.

**Exit gate:** a verified map of what exists, what is connected, and what is missing. Do not rebuild backend features or assume the prior reports match the current checkout.

### Phase 1 — Coherent application shell and working Workspace

1. Replace the current test-shell presentation with the shared enterprise application shell.
2. Add role-aware navigation and current-user/account area using the existing auth context.
3. Implement the conversation list/canvas/composer using existing conversation and agent request contracts.
4. Wire the send action to the real orchestration path. Remove/relocate mock-shell behavior; any retained mock must be explicitly labelled and never shown as real execution.
5. Add execution lifecycle/status presentation based on actual API responses. Do not fabricate progress events.
6. Render the existing validated `catalog-results` contract in the conversation.
7. Add useful loading, empty, denied, validation, network and server-error states.

**Exit gate:** `local-user` can sign in, submit a catalog request, trigger the actual protected tool and see its structured result in the Workspace. If it fails, show the precise failure rather than a mock success.

### Phase 2 — Approvals and History

1. Build the Approvals page against the existing approval API/protocol.
2. Show pending request context and allow only authorized separate same-tenant administrators to act.
3. Reflect backend-approved/expired/consumed states accurately; do not allow duplicate client actions to imply success.
4. Build History list and conversation restore using existing scoped endpoints.
5. Verify conversation/tool outcomes survive API restart with the same storage configuration.

**Exit gate:** user initiates approval-gated work; a different same-tenant `local-admin` approves; operation executes once; user sees outcome; conversation history survives API restart. Self-approval, wrong-tenant, expired and replay attempts fail.

### Phase 3 — Developer & Admin Console

1. Add a Console landing page with real health/runtime information.
2. Expose the existing tool registry metadata and permission requirements.
3. Add execution/diagnostic visibility only from existing safe telemetry/API contracts.
4. Add identity/access summary without raw JWT/token display.
5. Reuse the Approvals UI rather than creating a second approval implementation.
6. Mark unsupported capabilities and mock providers clearly.

**Exit gate:** an administrator/developer can inspect real platform capabilities and safe execution diagnostics without bypassing authorization or duplicating runtime logic.

### Phase 4 — UX hardening and acceptance

- Responsive desktop/tablet layout, keyboard navigation, visible focus, accessible labels and contrast.
- Consistent status and error language; correlation ID copy action where supported.
- No false success states; no mock/live ambiguity.
- Frontend unit/component tests for navigation, role visibility, chat lifecycle, result rendering and error states.
- API integration tests for permission and tenant boundaries remain authoritative.
- Browser verification for user and admin sessions, approvals, GenUI, history after API restart and logout.
- Run existing API/frontend/Pester/build checks; do not weaken tests or security to get green results.
- Update demo guide only with steps actually verified.

**Final acceptance:** a user can complete the real workspace catalog workflow; an admin can review/approve through a separate identity; structured results render; history survives API restart; the console exposes real safe metadata; and all denial paths remain enforced.

## 7. Explicit non-goals for this UX increment

- No new model provider or production AI integration.
- No broad MCP interoperability or remote MCP transport.
- No arbitrary model-generated HTML/code or unrestricted component renderer.
- No new database, multi-instance persistence or production storage migration.
- No Entra ID or multi-issuer runtime expansion.
- No Azure/Icertis-specific integration in the generic core.
- No redesign of orchestration, authorization, tool execution or persistence unless Phase 0 proves a concrete defect.
- No additional dashboard metrics, charts or configuration editing without a real backend source and user need.

## 8. Guardrails for Codex execution

- Work from the current dirty worktree; do not reset, clean, stash, overwrite or discard user changes.
- No branch switch, staging, commit, push, merge or rebase.
- No TLS/revocation bypass, permission broadening, tenant isolation weakening or token logging.
- No Keycloak data/volume reset and no changes to local secrets/certificates unless separately authorized.
- Prefer small cohesive changes with tests and screenshots/evidence after each phase.
- Before adding a dependency, explain why existing React/CSS capabilities are insufficient.
- After each phase, report exact files changed, tests run, browser behavior verified, remaining gaps, and whether behavior is real, mocked or unverified.
- Do not start Phase 2/3 until Phase 1's real user journey works in the browser.
- If the current 403 blocks Phase 1, fix its proven root cause first; do not paper over it with UI changes.

## 9. Definition of done

The default landing page feels like a usable enterprise agent workspace, not a developer test form. A normal user can complete a real catalog interaction and see structured results. An administrator can use the same application to review and approve eligible requests. Developers can inspect actual tool metadata and safe execution diagnostics in the Console. Identity, authorization, tenant isolation, approval and persistence remain enforced by the existing backend. The UI never claims a mock response is a real agent/tool execution.
