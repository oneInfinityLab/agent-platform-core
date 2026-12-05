# Milestone 1C OIDC/JWT Authentication Implementation Execution Plan

> This document preserves the complete master execution prompt supplied for Milestone 1C.

> **Historical prompt reconciliation (2026-12-05):** This file records the original execution plan, not a current runbook. It references the implementation's initial branch/baseline and contains early wording that made `nbf` mandatory. ADR-0010 is now Accepted and the implementation requires `exp`, validates `nbf` when present, and permits `nbf` to be absent. The corrected statements below supersede only the earlier mandatory-presence wording; the remaining prompt is retained as historical execution context.

# MASTER EXECUTION — Milestone 1C: Production OIDC/JWT Authentication

## 0. Mission and authorization

You are implementing Milestone 1C of `agent-platform-core`.

The user has reviewed and accepted the Milestone 1C architecture direction and the implementation-readiness assessment dated 2026-12-04.

You are authorized to:
- Verify the readiness assessment.
- Finalize ADR-0010 if its contents match the accepted architecture.
- Make necessary, bounded documentation corrections.
- Create the dedicated implementation branch.
- Correct the loopback-only network-binding security defect.
- Resolve and verify compatible authentication dependencies.
- Implement single-issuer OIDC/JWT authentication.
- Integrate authentication with existing provider-neutral authorization.
- Build local simulated OIDC test infrastructure.
- Implement and execute security/integration tests.
- Synchronize documentation and operational handoff.
- Produce a detailed implementation and verification report.

This is authorization to implement Milestone 1C, not authorization to expand the platform into a general identity-management or tool-execution system.

Work autonomously through the stages below. Do not ask for routine approval between stages.

Stop only when:
- A genuine architecture conflict appears.
- A security requirement cannot be met safely.
- Existing user changes could be lost.
- The actual package/framework behavior prevents an accepted requirement.
- A destructive Git operation would be necessary.
- A prerequisite cannot be resolved within the approved scope.

When blocked, preserve completed work and provide a precise recovery report.

---

# 1. Repository baseline and preservation

## Save this execution prompt in the repository

Before starting implementation, save the complete master execution prompt supplied in this Codex task as:

`docs/development/milestone-1c-oidc-jwt-execution-plan.md`

Requirements:

- Preserve the complete prompt, including its stages, acceptance criteria, Git restrictions and final reporting requirements.
- Use Markdown formatting.
- Do not shorten, summarize or replace it with a checklist.
- Create the `docs/development` directory only if it does not already exist.
- If the target file already exists, inspect it first. Do not overwrite unrelated or newer content without reconciling it.
- Include a short document header identifying it as the Milestone 1C OIDC/JWT implementation execution plan.
- Verify the saved file contains the complete prompt before proceeding.
- Include this file in the final Git change summary.
- Do not stage or commit it.

This is a documentation artifact within the implementation branch, not a separate implementation task. Continue with the execution stages after verifying the saved file.

Repository:

`C:\Projects\2026\Presales Agent\agent-platform-core`

Expected current branch:

`feature/solution-skeleton`

Target implementation branch:

`feature/milestone-1c-oidc-authentication`

The readiness assessment identifies:

- Actual HEAD: `a1da80c`
- Two local commits ahead of origin: `a1da80c`, `3968e3b`
- .NET SDK: 10.0.404
- ASP.NET Core/.NET runtime: 10.0.15
- API and test projects target `net10.0`
- No direct JWT Bearer package currently referenced.
- No production OIDC handler.
- No local OIDC issuer fixture.

The previous readiness report also identified pre-existing working-tree changes and untracked files.

## Mandatory preflight

Before any modification, capture:

```powershell
Get-Location
git rev-parse --show-toplevel
git rev-parse HEAD
git branch --show-current
git status --short
git log origin/feature/solution-skeleton..HEAD --oneline
git diff --stat
git ls-files --others --exclude-standard
```

Inspect the actual Git history and working tree. Do not rely exclusively on the readiness report because it may have become stale.

Preserve:

- Both existing local commits and their ancestry.
- All tracked modifications.
- All untracked files.
- `agent-platform-core.code-workspace`.
- Existing architecture documentation and review history.
- Any unrelated work in progress.

Never use:
- `git reset`
- `git clean`
- `git stash`
- forced checkout
- branch deletion
- history rewriting
- automatic commit amendments

Do not stage files merely to make branch switching easier.

If switching branches would lose or overwrite anything, stop and report the exact conflict.

---

# 2. Architecture and documentation verification

Read these authoritative files:

- `docs/decisions/0010-replaceable-oidc-authentication.md`
- `docs/architecture/architecture-review-log.md`
- `docs/architecture/oidc-jwt-authentication-proposal.md`
- `docs/architecture/oidc-jwt-remaining-decisions-review.md`
- `docs/architecture/milestone-1c-implementation-readiness.md`
- `docs/architecture/system-overview.md`
- `docs/roadmap/README.md`
- `docs/development/codex-handoff.md`

Use the actual repository paths. The readiness assessment established that `architecture.md` and `docs/roadmap.md` do not exist; their equivalents are `system-overview.md` and `docs/roadmap/README.md`.

Verify consistency with REV-005, REV-006 and REV-007.

## Formal ADR approval

The user has authorized proceeding with the accepted architecture.

Inspect ADR-0010 in full.

If all previously accepted requirements are present and there is no substantive contradiction:

- Change ADR-0010 from Proposed to Accepted.
- Record the decision date as 2026-12-04.
- Preserve its rationale and existing structure.
- Record that approval authorizes the bounded single-issuer Milestone 1C architecture.
- Do not interpret approval as approval for multi-provider runtime support or immediate revocation.

If an unresolved substantive contradiction exists, retain Proposed and stop before implementation.

Synchronize the architecture review log to reflect the formal decision, preserving its append-only chronological convention.

Do not rewrite REV-005, REV-006 or REV-007.

## Accepted architecture baseline

The following requirements are binding:

1. Standard ASP.NET Core JWT Bearer authentication.
2. OIDC discovery from a fixed configured issuer.
3. One issuer and one audience per deployment.
4. Exact issuer and audience validation.
5. RS256-only initial algorithm allowlist.
6. HTTPS metadata.
7. `MapInboundClaims = false`.
8. `SaveToken = false`.
9. `IncludeErrorDetails = false`.
10. `RequireHttpsMetadata = true`.
11. Explicit subject, tenant and permission claim mappings.
12. Exact case-sensitive permission allowlist.
13. No implicit role/group/scope permission expansion.
14. Duplicate identical permission claims are deduplicated.
15. Conflicting duplicate singular claims, including subject and tenant, reject the identity.
16. Malformed and unknown permissions grant nothing.
17. 60-second clock skew.
18. 5–15-minute issuer access-token issuance target.
19. Standard signature, required expiration, and lifetime validation; validate an optional not-before (`nbf`) claim when present.
20. No custom maximum-token-lifetime validator without a demonstrated requirement.
21. Fail-closed startup and deny-by-default authorization.
22. Immutable authentication configuration after startup.
23. Provider-neutral application identity.
24. Authorization before model invocation.
25. Tenant/resource ownership validation.
26. Loopback-only binding regardless of authentication registration.
27. No token-controlled discovery or metadata destinations.

---

# 3. Create the dedicated implementation branch

Create:

`feature/milestone-1c-oidc-authentication`

The new branch must start from the verified current local HEAD of `feature/solution-skeleton`, including both existing local commits.

Do not branch from:
- `main`
- `develop`
- `origin/develop`
- an assumed remote baseline

Before switching, verify that all existing tracked and untracked changes can be carried forward without loss.

Create the branch without staging or committing unrelated changes.

After switching, verify:

- Branch name is correct.
- HEAD is the expected foundation commit.
- The two local commits remain in ancestry.
- Existing modifications remain present.
- Existing untracked files remain present.
- Workspace file remains untouched.

Do not push the branch.

---

# 4. Stage A — Mandatory loopback-only security remediation

This is the first implementation gate.

Inspect:

`src/AgentPlatform.Api/Security/ApiNetworkBindingPolicy.cs`

Specifically investigate the trusted-authentication marker early return identified in the readiness assessment.

The current behavior allows authentication marker registration to bypass listener validation. This contradicts the accepted architecture.

## Required correction

Loopback-only enforcement must apply regardless of:
- Reject-all authentication.
- Valid JWT authentication.
- Trusted validator registration.
- Authorization service registration.
- Endpoint route registration.

Review all supported configuration paths:

- ASP.NET Core URLs.
- Host URLs.
- Environment variables.
- Command-line configuration.
- HTTP/HTTPS port settings.
- Kestrel endpoint configuration.
- Dependency injection and supported listener registrations.
- Programmatic Kestrel listener configuration, where applicable.

Requirements:

- Loopback addresses are accepted.
- External IPv4 addresses are rejected.
- External IPv6 addresses are rejected.
- Wildcard addresses such as `0.0.0.0` and `::` are rejected.
- Incomplete or ambiguous endpoint configuration fails closed.
- Trusted authentication registration never bypasses the policy.
- Unsupported programmatic listener paths must not silently bypass the restriction.

Review the test:

`External_binding_is_allowed_only_with_trusted_validator_and_route_services_registered`

Remove or rewrite the behavior that expects external binding to succeed.

## Required tests

- Loopback default.
- Valid IPv4 loopback.
- Valid IPv6 loopback, where supported.
- External IPv4.
- External IPv6.
- Wildcard addresses.
- URL configuration.
- Host settings.
- Command-line configuration.
- Environment configuration.
- HTTP/HTTPS port settings.
- Kestrel endpoint configuration.
- Incomplete Kestrel endpoint configuration.
- Trusted authentication registration with unsafe binding.
- Actual started host reports only loopback listener addresses.

Do not add reverse-proxy, forwarded-header, external listener or container-ingress support.

Run focused network tests.

**Gate A:** Do not proceed to production authentication implementation until loopback enforcement and regression tests pass.

---

# 5. Stage B — Select and verify authentication dependencies

The API currently has no direct JWT Bearer dependency.

Inspect:
- Target framework.
- Installed SDK/runtime.
- Existing package versions.
- Existing transitive IdentityModel dependencies.
- Package compatibility.

Select an explicit stable, patched JWT Bearer package compatible with `net10.0`.

Requirements:

- Prefer the matching supported ASP.NET Core 10 servicing version.
- Do not use preview packages.
- Do not arbitrarily mix major versions of Microsoft.IdentityModel packages.
- Avoid unnecessary direct package references.
- Pin the selected direct package version explicitly.
- Inspect the resolved transitive dependency graph after restore.

Use official Microsoft package/API documentation and actual package metadata.

Do not invent a version if NuGet cannot be reached.

If package restore is unavailable:
- Preserve the current project files.
- Report the exact network/package blocker.
- Do not implement against guessed APIs.

## Verify the actual resolved IdentityModel version

Inspect:

- `project.assets.json`
- `dotnet list package --include-transitive`
- Actual package APIs/source/documentation for the resolved version.

Verify:

1. Duplicate singular claim handling.
2. Duplicate permission claim handling.
3. Inbound claim mapping.
4. Audience comparison behavior.
5. Trailing-slash audience behavior.
6. Case-sensitive audience comparison.
7. RS256 allowlisting.
8. Signature validation.
9. Required expiration and lifetime validation; validate `nbf` when present (`nbf` itself is optional).
10. Metadata refresh behavior.
11. Unknown `kid` refresh behavior.
12. Known removed signing-key behavior.
13. Cache and last-known-good behavior.
14. Logging and token-detail controls.

## Critical duplicate-claim proof

Create synthetic signed JWTs containing:

- One subject.
- Duplicate identical subject.
- Conflicting duplicate subject.
- Duplicate identical tenant.
- Conflicting duplicate tenant.
- Duplicate identical permissions.
- Conflicting/malformed permissions.

Determine whether the selected standard handler preserves the necessary values in the authenticated principal.

If duplicate singular claims are collapsed or normalized so that the conflict cannot be reliably detected:

- Do not silently accept the identity.
- Do not write a custom JWT parser.
- Investigate a standard-handler-compatible, fail-closed approach.
- If no acceptable approach exists, stop and report the blocker.

Implement explicit application-level claim semantics after successful standard JWT validation.

## Exact audience validation

Current IdentityModel documentation indicates that audience comparison may ignore trailing slashes by default.

Inspect the actual selected version.

If supported, configure:

`IgnoreTrailingSlashWhenValidatingAudience = false`

Test:
- Exact match.
- Case mismatch.
- Trailing slash mismatch.
- Different audience.
- Multiple audiences.

Do not implement a custom audience validator without a demonstrated need.

**Gate B:** Package compatibility, exact audience semantics and duplicate-claim behavior must be proven before relying on them in the production identity mapper.

---

# 6. Stage C — OIDC/JWT configuration and authentication

Use standard ASP.NET Core authentication middleware and JWT Bearer handling.

Do not implement:
- Custom JWT parsing.
- Custom signature verification.
- Custom discovery.
- Custom JWKS retrieval.
- Custom token issuance.

## Configuration design

Use a small strongly typed options model.

Suggested configuration keys:

`Authentication:Oidc:Issuer`

`Authentication:Oidc:Audience`

`Authentication:Oidc:SubjectClaimType`

`Authentication:Oidc:TenantClaimType`

`Authentication:Oidc:PermissionClaimType`

`Authentication:Oidc:PermissionMap`

These are configuration key names only. Do not invent real values.

Requirements:

- Exactly one configured issuer.
- Exactly one configured audience.
- Fixed HTTPS discovery authority.
- Exact issuer validation.
- Exact audience validation.
- RS256-only allowlist.
- Required signature validation.
- Required expiration validation.
- Validate not-before (`nbf`) when present; do not require the optional claim to be present.
- Required signed tokens.
- 60-second clock skew.
- Explicit claim mapping.
- Explicit permission allowlist.
- Immutable configuration after startup.
- Fail-closed startup for incomplete/invalid configuration.

No configuration means reject-all behavior.

A partial OIDC configuration must fail startup rather than silently fall back to a permissive configuration.

Do not use a Boolean such as `Enabled=true` as proof that an authentication provider is trusted.

## Explicit JWT Bearer options

Configure and test:

- `MapInboundClaims = false`
- `SaveToken = false`
- `IncludeErrorDetails = false`
- `RequireHttpsMetadata = true`
- `RefreshOnIssuerKeyNotFound = true`

Configure `TokenValidationParameters` explicitly:

- Issuer validation.
- Audience validation.
- Signing-key validation.
- Lifetime validation.
- Required expiration.
- Required signed tokens.
- `ValidAlgorithms` containing only RS256.
- 60-second `ClockSkew`.
- Exact audience behavior.

Assert effective handler options in tests. Do not rely on framework defaults.

## Identity mapping

Use validated issuer plus subject as the stable identity.

Preserve the provider-neutral identity boundary.

The application layer must not depend on:
- `ClaimsPrincipal`.
- `HttpContext`.
- `JwtBearerOptions`.
- IdentityModel types.
- Provider SDK types.

Map authenticated principal claims into the existing application identity/context abstractions.

Retain restricted identity construction.

Never accept request-body identity fields as authoritative.

## Claim semantics

Implement:

| Claim condition | Required result |
|---|---|
| Missing subject | Reject identity |
| Empty subject | Reject identity |
| Conflicting duplicate subject | Reject identity |
| Conflicting duplicate tenant | Reject identity |
| Duplicate identical permission | Deduplicate |
| Malformed permission | Grant nothing |
| Unknown permission | Grant nothing |
| Role/group only | Grant nothing |
| Scope/scp only | Grant nothing |
| Wildcard permission | Grant nothing |

Do not merge identities using email, username or display name.

Do not introduce account linking.

## Authorization middleware

Integrate:

- `UseAuthentication`.
- Trusted principal-to-application identity mapping.
- `UseAuthorization`.

Ensure correct middleware ordering.

Add:
- Explicit fallback authorization policy.
- Explicit endpoint metadata.
- Explicit authentication requirements for protected endpoints.
- Explicit `.AllowAnonymous()` for approved anonymous endpoints.

Preserve existing application-level authorization and resource ownership checks.

The agent endpoint must retain:
- `agent:respond` permission requirement.
- Tenant/resource ownership verification.
- Authorization before model invocation.
- Existing second authorization check in the orchestrator.

Do not weaken the existing deny-by-default authorizer.

---

# 7. Stage D — Local simulated OIDC issuer

Extend the existing API test project and Kestrel infrastructure initially.

Do not create a separate test project unless a demonstrated technical reason requires one.

Create a disposable simulated OIDC issuer fixture.

It must support:

- Discovery metadata.
- JWKS endpoint.
- Ephemeral RS256 keys.
- Synthetic access tokens.
- Configurable test issuer and audience.
- Key overlap and rotation.
- Key removal.
- Invalid metadata issuer.
- Malformed metadata/JWKS.
- Metadata endpoint failures.
- Controlled delays and refresh scenarios.

## TLS requirement

Keep `RequireHttpsMetadata = true`, including integration tests.

Use a local HTTPS fixture with an ephemeral test certificate.

Any certificate trust customization must exist only in test composition and be scoped to that test certificate.

Do not disable HTTPS metadata validation to simplify tests.

Do not use public identity providers or real credentials.

Keep all test infrastructure loopback-only.

Use isolated configuration managers and fixtures to prevent cache contamination.

---

# 8. Stage E — Security and integration tests

Implement the complete test matrix.

## Authentication

- Missing token.
- Malformed token.
- Invalid signature.
- Expired token.
- Future not-before.
- Wrong issuer.
- Wrong audience.
- Case-mismatched audience.
- Trailing-slash-mismatched audience.
- Unsupported algorithm.
- Unsigned token.
- Symmetric algorithm token.
- Unknown signing key.
- Metadata unavailable.
- Invalid metadata issuer.
- HTTPS metadata requirement.

## Claims and identity

- Missing subject.
- Empty subject.
- Duplicate identical subject.
- Conflicting duplicate subject.
- Conflicting duplicate tenant.
- Duplicate identical permissions.
- Malformed permissions.
- Unknown permissions.
- Role/group/scope-only token.
- Wildcard permission.
- Missing required tenant.
- Same subject under different issuers remains different identity.

## Authorization

- Anonymous access to protected endpoint.
- Authenticated identity without permission.
- Cross-tenant access.
- Cross-user access.
- Resource ownership spoofing.
- Missing ownership record.
- Request body attempts to override identity.
- Unauthorized request never calls model provider.
- Valid authorized request succeeds.
- Orchestrator performs its second authorization check.

## Endpoint classification

Current endpoints identified:

- `GET /api/health`: explicitly anonymous, fixed liveness only.
- `POST /api/agent/responses`: authenticated and application-authorized.

Add an endpoint inventory/coverage test so future routes cannot silently become unclassified.

## Network security

Repeat and retain all Stage A network tests after authentication registration is enabled.

Prove valid JWT configuration cannot permit external binding.

## Key lifecycle

- Valid key accepted.
- Replacement key accepted.
- Removed key rejected.
- Unknown key triggers supported refresh.
- Known removed key behavior verified.
- Metadata refresh outage behavior verified.
- Effective key state can be inspected on each test instance.

Separate:
- Unit tests.
- Options/startup tests.
- Mapper tests.
- Kestrel integration tests.
- Operational verification exercises.

Do not claim a unit test proves fleet-wide key revocation.

---

# 9. Stage F — Logging, health and operational readiness

Review logging behavior of the actual resolved framework packages.

Never log:
- Raw JWTs.
- Bearer tokens.
- Private keys.
- Client secrets.
- Sensitive claim values.
- Full principals.
- Unnecessary personal data.

Review:
- `IncludeErrorDetails`.
- IdentityModel logging defaults.
- Token-ID logging.
- Validation exception logging.
- Captured logger output.
- Correlation IDs.

Return generic authentication failures.

Keep public `/api/health` as minimal liveness only.

Do not expose publicly:
- Issuer details.
- Signing-key details.
- Tenant information.
- Authentication configuration.
- Internal readiness diagnostics.

Document that loopback-only binding is not sufficient protection if another local proxy, container port mapping or host ingress exposes the service.

Do not add reverse-proxy support.

## Emergency key-removal procedure

Document and verify the operational process:

1. Identify compromised issuer/key through a trusted incident channel.
2. Remove affected instances from serving traffic.
3. Stop or isolate instances while trust is unverified.
4. Perform issuer-side key disablement/rotation.
5. Refresh trusted metadata through supported mechanisms.
6. Inspect effective validation keys on every active instance.
7. Test old-key synthetic token rejection.
8. Test approved replacement-key acceptance.
9. Record instance coverage, configuration version and verification time.
10. Resume traffic only after every serving instance passes.

If issuer-wide trust is compromised, disabling one key is insufficient.

Restart alone is never proof of key removal.

Do not invent an emergency SLA.

---

# 10. Stage G — Documentation and roadmap synchronization

Update documentation to reflect the actual implemented behavior.

Authorized documents:

- `docs/decisions/0010-replaceable-oidc-authentication.md`
- `docs/architecture/architecture-review-log.md`
- `docs/architecture/oidc-jwt-authentication-proposal.md`
- `docs/architecture/milestone-1c-implementation-readiness.md`
- `docs/roadmap/README.md`
- `docs/development/codex-handoff.md`
- Relevant setup/security documentation if it already exists.

Do not create unnecessary documentation files.

Preserve REV-005, REV-006 and REV-007 as historical records.

Clearly distinguish:

- Accepted architecture.
- Implemented behavior.
- Verified behavior.
- Deferred capabilities.
- Open design questions.
- Deployment-specific configuration.

Correct stale roadmap wording about loopback enforcement.

Update the Codex handoff with:
- Actual branch.
- Actual HEAD.
- Current working-tree status.
- Actual build/test results.
- Remaining implementation gaps.
- Current milestone status.

Do not claim production readiness merely because JWT authentication works.

The following remain outside Milestone 1C:
- Persistent ownership storage.
- Real enterprise IdP deployment configuration.
- Immediate user revocation.
- Multi-provider runtime support.
- MCP/tool execution.
- Reverse-proxy support.

---

# 11. Stage H — Build and final verification

Run:

```powershell
dotnet restore src/AgentPlatform.Api/AgentPlatform.Api.csproj

dotnet restore tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj

dotnet build src/AgentPlatform.Api/AgentPlatform.Api.csproj --configuration Release

dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release

git diff --check
```

Also run focused test groups during development, including network-policy, claim-mapping, authentication, authorization and Kestrel tests.

Inspect:
- Resolved package graph.
- Effective authentication options.
- Endpoint classifications.
- Actual bound listener addresses.
- Captured logs.
- Git diff.
- Final Git status.

If a build/test fails:
- Diagnose it.
- Correct implementation issues within scope.
- Rerun the affected tests.
- Report unresolved failures honestly.

Never weaken tests or assertions merely to achieve a passing result.

Do not delete generated assets or unrelated build output.

---

# 12. Milestone 1C acceptance criteria

Declare Milestone 1C complete only when:

1. ADR-0010 is formally Accepted.
2. Standard JWT Bearer/OIDC discovery is implemented.
3. Single issuer and audience are explicitly configured.
4. Exact issuer/audience behavior is verified.
5. RS256 is explicitly enforced.
6. Signature, required expiration, and lifetime validation are verified; `nbf` is validated when present, but its presence is not required.
7. Claim semantics meet the accepted rules.
8. Provider-neutral identity contracts are preserved.
9. Deny-by-default authorization remains effective.
10. Endpoint authorization metadata is explicit.
11. Tenant and resource ownership checks pass.
12. Authorization occurs before model invocation.
13. Health endpoint exposes only approved liveness.
14. Loopback-only binding is unconditional.
15. Trusted authentication cannot bypass network enforcement.
16. Local simulated OIDC integration tests pass.
17. Signing-key behavior is tested against actual resolved dependencies.
18. Sensitive data is not leaked through responses or logs.
19. Release build passes.
20. Full relevant API test suite passes.
21. Documentation and handoff match actual implementation.
22. No out-of-scope capability has been introduced.

If any criterion remains unmet, report Milestone 1C as partially complete or blocked.

Do not overstate verification.

---

# 13. Git and execution boundaries

Work only on:

`feature/milestone-1c-oidc-authentication`

Preserve:
- Existing two local commits and ancestry.
- Existing user modifications.
- Existing untracked files.
- Workspace file.

Do not:
- Modify `main` or `develop`.
- Push.
- Merge.
- Create PR.
- Stage unrelated files.
- Automatically commit.
- Amend existing commits.
- Rewrite history.
- Discard unrelated changes.

Leave implementation changes visible for review.

If the branch cannot be created without losing work, stop and report the exact issue.

---

# 14. Final report

Provide a detailed implementation report containing:

## Repository
- Starting branch and HEAD.
- New branch and base commit.
- Existing local commits preserved.
- Final Git status.
- Files modified and created.

## Architecture
- ADR-0010 approval status.
- Requirements implemented.
- Any deviations and rationale.
- Deferred capabilities preserved.

## Authentication
- Package versions.
- Effective JWT Bearer options.
- Issuer/audience configuration model.
- Claim mapping behavior.
- Authorization integration.

## Security
- Loopback remediation.
- Endpoint classification.
- Tenant/resource isolation.
- Logging and health behavior.
- Signing-key lifecycle behavior.

## Verification
- Restore result.
- Release build result.
- Unit-test counts.
- Integration-test counts.
- Security-test results.
- `git diff --check` result.

## Remaining limitations
- Deployment-specific configuration.
- Operational key-removal requirements.
- Persistent ownership limitations.
- Any failed or unverified behavior.

## Final status

Choose exactly one:

- **Milestone 1C complete**
- **Milestone 1C partially complete**
- **Milestone 1C blocked**

Explain why.

Do not claim completion if any acceptance criterion remains unmet.

---

# Final execution principle

Build the smallest secure, maintainable single-issuer authentication foundation that fits the existing provider-neutral architecture.

Do not redesign stable application abstractions.

Do not add speculative future features.

Do not let convenience weaken security.

Preserve the existing platform foundation and its decision history.

The objective is not merely to make a JWT work. The objective is to establish a replaceable authentication boundary that can support future identity providers without redesigning application authorization contracts.

---

## Post-implementation verification record (2026-12-05)

- The logout flow was inspected against the installed `oidc-client-ts` 3.5 implementation. Normal redirect sign-out removes the stored user before creating the end-session request. `AuthProvider` now also clears the local user if redirect setup fails before the library reaches that cleanup.
- Frontend automated tests cover both `local-user` and `local-admin` identities: local user state clears, subsequent protected calls do not send a request without an access token, remount remains signed out, and sign-in redirect can be initiated again. A separate test covers sign-out redirect setup failure. These are Vitest/jsdom checks, not a real Keycloak browser logout.
- Full API suite: 129 passed, 0 failed, 0 skipped using existing restored local packages. A normal NuGet restore attempt failed with `NU1301` because `api.nuget.org` was unreachable in this environment; the cached-package `--no-restore` test run succeeded.
- Frontend suite: 17 passed. Frontend production build succeeded.
- Keycloak provisioning Pester suite: 12 passed using mocked REST calls and a process-scoped execution-policy bypass.
- Real Keycloak browser logout and fresh re-login for both demo accounts remain pending manual verification. The API does not immediately revoke an already-issued self-contained JWT; it may remain valid until expiration, consistent with ADR-0010's deferred individual-token revocation decision. This record does not claim production readiness.
