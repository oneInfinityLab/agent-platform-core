# Architecture Review Log

This file is the chronological history of architecture and engineering reviews for Agent Platform Core. It records reasoning and dispositions; it does not replace formal ADRs, security policy, the roadmap, or the operational handoff.

## REV-001 — Initial platform architecture

1. **Review ID, title, and date**
   REV-001 — Initial platform architecture — 2026-12-03.

2. **Scope**
   Repository boundaries, technology direction, provider neutrality, security boundaries, renderer strategy, and license. Delivery status of every target architecture component was not reviewed.

3. **Context and problem statement**
   The project documents three related outcomes that should share generic contracts without mixing renderer dependencies, organization-specific integrations, or sensitive data. The generic core must support local/self-hosted use and allow optional enterprise adapters.

4. **Options and alternatives considered**
   The accepted ADRs establish a provider-neutral core with optional adapters (ADR-0001), custom schema-driven GenUI (ADR-0002), OpenUI as a separate variant (ADR-0003), and a three-repository strategy (ADR-0004). The accepted technology direction and .NET 10 upgrade are in ADR-0006 and ADR-0007. ADR-0005 establishes security-by-default requirements. Detailed alternatives beyond those recorded in the ADRs: **Historical rationale not recorded in available project evidence.**

5. **Findings**
   - `agent-platform-core` is the public, generic, provider-neutral Apache-2.0 foundation.
   - Frontend direction is React + TypeScript + Vite; backend is .NET 10.
   - Semantic Kernel stays behind provider-neutral abstractions.
   - MCP is an independent tool-integration boundary.
   - GenUI uses a custom schema-driven contract and allowlisted component registry; model output is data, not executable code. Arbitrary generated HTML/JavaScript was rejected as an unsafe and hard-to-maintain boundary in ADR-0002.
   - `agent-platform-openui` is a separate future repository, so its runtime, dependencies, telemetry, and tool bridge can be evaluated independently.
   - A separate future Solutions Advisory implementation can add approved enterprise/Azure integrations without putting company/customer data or proprietary settings in the public core.
   - The rationale in ADR-0001 is portability: hard-wiring Azure or a model vendor would reduce portability. ADR-0004 records the goal of keeping the generic, OpenUI, and enterprise outcomes separate.

6. **Disposition register**

   | Item | Architecture disposition | Implementation state | Verification state |
   |---|---|---|---|
   | Provider-neutral core and optional adapters | Accepted — ADR-0001 | Partially implemented; current provider abstractions are documented in README and handoff | Not a complete target architecture verification |
   | Custom schema-driven GenUI and component allowlist | Accepted — ADR-0002 | Renderer not implemented per README/handoff | Pending implementation |
   | Separate OpenUI and Solutions Advisory repositories | Accepted — ADR-0003 and ADR-0004 | Future repositories are not created | Not applicable |
   | React + TypeScript + Vite and .NET 10 direction | Accepted — ADR-0006/0007 | React/Vite frontend and .NET 10 API are present per handoff | Handoff records .NET build; frontend verification remains pending |
   | Security-by-default boundaries | Accepted — ADR-0005 | Implemented incrementally; see REV-002 and REV-003 | See milestone-specific evidence |
7. **Rationale**
   Repository separation supports provider neutrality, isolates OpenUI and enterprise-specific risk/dependencies, and keeps customer/company information out of the public core. Schema validation and an allowlist keep model-generated UI non-executable. These reasons are recorded in ADR-0001 through ADR-0005; no additional rationale is inferred here.

8. **Implementation and verification evidence**
   - [ADR-0001](../decisions/0001-provider-neutral-core.md) through [ADR-0007](../decisions/0007-upgrade-to-dotnet-10.md); especially ADR-0001 through ADR-0005 for portability, GenUI, repository separation, and security.
   - [README](../../README.md), [system overview](system-overview.md), and [long-term architecture diagram](diagrams/agent-platform-long-term-architecture.jpg).
   - The diagram was added in commit `488b2b79b9f6c0ecd4c18ded83ce25ae2e2a0760` (`docs: add long-term platform architecture diagram`, 2026-12-03). Its documentation identifies it as intended architecture, not an implementation inventory.

9. **Known limitations**
   The OpenUI and Solutions Advisory repositories remain future work. The custom GenUI renderer and several target architecture components are not implemented. Do not interpret the target architecture diagram as delivered capability.

10. **Outstanding questions and follow-up conditions**
    Define extension/upgrade mechanics before the enterprise implementation diverges, as ADR-0004 requires. Evaluate OpenUI in its separate repository before any integration decision. Implement and verify the custom GenUI contract/renderer before marking that capability complete.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0001–0007; Milestone 0 and Milestone 1; README; `docs/architecture/system-overview.md`; `docs/architecture/diagrams/agent-platform-long-term-architecture.jpg`.

12. **Review status**
    Recorded from accepted ADRs and repository documentation. Architecture decisions listed as Accepted have formal ADRs; implementation state remains separate as shown above.

## REV-002 — Milestone 1A: trusted identity and authorization scaffold

1. **Review ID, title, and date**
   REV-002 — Milestone 1A: trusted identity and authorization scaffold — 2026-12-03.

2. **Scope**
   Trusted request identity, operation/resource authorization, initial network binding protection, and the API/model invocation boundary. Production identity-provider integration was explicitly out of scope.

3. **Context and problem statement**
   The API needed an identity and authorization boundary before any production identity provider had been selected. Connecting an agent flow without a trusted identity would make authorization claims untrustworthy.

4. **Options and alternatives considered**
   The scaffold uses a server-side `IRequestIdentityValidator`, `AuthenticationContext`, restricted `AuthenticatedIdentity` construction, and deny-by-default application authorization. The default `RejectAllRequestIdentityValidator` rejects credentials. No production JWT/identity provider was selected. The available ADR records the chosen scaffold; other implementation alternatives: **Historical rationale not recorded in available project evidence.**

5. **Findings**
   - Identity is established in the server authentication boundary, not from request-body fields.
   - Authorization is deny-by-default and checks operation permission and resource scope.
   - Resource scope is intended to be evaluated from server-side ownership data.
   - The initial boundary keeps the API local/loopback while production authentication is absent.
   - No real JWT validator or identity provider is present. This was an intentional fail-closed scaffold, not production authentication and not an authorization to accept unvalidated tokens.

6. **Disposition register**

   | Item | Architecture disposition | Implementation state | Verification state |
   |---|---|---|---|
   | Provider-neutral identity boundary with reject-all default | Accepted — ADR-0009 | Implemented in the API scaffold | Security suite evidence is recorded in handoff |
   | Deny-by-default operation authorization | Accepted — ADR-0009 | Implemented for the agent response path | Integration tests recorded in handoff and source |
   | Restricted construction and server-side identity context | Accepted — ADR-0009 | Implemented | Constructor and HTTP pipeline tests exist |
   | No production JWT/identity provider | Accepted constraint in ADR-0009 | Not implemented by design | No JWT validator is present in the reviewed project state |
   | Production use of synthetic ownership | Deferred until an authoritative store exists | In-memory implementation only | Not production storage |
7. **Rationale**
   ADR-0009 records that authentication should remain provider-neutral until a provider is selected, the default should reject credentials, identity should be established only after trusted validation, and resource owner/tenant information should come from server-side lookup. This scaffold establishes the security boundary without claiming production authentication.

8. **Implementation and verification evidence**
   - Commit `bfb8332ceade3c8e938902e6d5cff507d5844d36` (`feat(security): add trusted identity and authorization boundary`, 2026-12-03) introduced the boundary and ADR-0009.
   - [ADR-0009](../decisions/0009-trusted-identity-and-authorization.md), [AuthorizationTests.cs](../../tests/AgentPlatform.Api.Tests/Security/AuthorizationTests.cs), `src/AgentPlatform.Api/Security/AuthenticatedIdentity.cs`, `AuthenticationContext.cs`, `IRequestIdentityValidator.cs`, and `RequestAuthenticationMiddleware.cs`.
   - The current handoff records 36 passing API tests after the subsequent 1B hardening. No separate 1A test count is asserted here.

9. **Known limitations**
   Reject-all prevents authenticated agent responses until a trusted validator exists. Ownership was later hardened to use `IResourceOwnershipLookup`, but remains synthetic/in-memory. `/api/health` is public. No production authentication or immediate token lifecycle exists.

10. **Outstanding questions and follow-up conditions**
    Select and review a production authentication adapter before accepting tokens. Replace in-memory ownership before using real resources. Keep all operation paths deny-by-default and authorize before model/tool/data access.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0005 and ADR-0009; Milestone 1A; `AgentPlatformApplication.cs`; `RequestAuthenticationMiddleware.cs`; `AuthenticatedIdentity.cs`; `AuthenticationContext.cs`; `AuthorizationTests.cs`; security baseline.

12. **Review status**
    Recorded. The scaffold is implemented; production identity-provider integration is deliberately absent. ADR-0009 is Accepted; this does not mean production authentication is implemented.

## REV-003 — Milestone 1B: security boundary hardening

1. **Review ID, title, and date**
   REV-003 — Milestone 1B: security boundary hardening — 2026-12-03.

2. **Scope**
   External-binding readiness, identity provenance, authoritative ownership lookup, authorization ordering, HTTP integration tests, and logging redaction. JWT/OIDC, tool execution, and MCP execution were out of scope.

3. **Context and problem statement**
   The earlier binding override did not prove that trusted authentication and route authorization were actually registered. The boundary needed to fail closed when service registration could not be verified and prove authorization occurred before model invocation.

4. **Options and alternatives considered**
   The accepted ADR-0009 hardening derives readiness from trusted validator/authorizer and required services instead of a Boolean configuration assertion. It keeps loopback binding when readiness cannot be verified. No reverse-proxy support was added. Other historical alternatives: **Historical rationale not recorded in available project evidence.**

5. **Findings**
   - Boolean-only external-binding bypass was removed; unverifiable validator factories and incomplete authentication/authorization service registrations fail closed.
   - `AuthenticatedIdentity` construction is restricted to the trusted authentication boundary.
   - The HTTP handler and orchestrator authorize before the model provider is invoked.
   - `IResourceOwnershipLookup` resolves owner and tenant from application storage; requests provide resource identifiers, not ownership metadata. The shipped lookup is immutable in-memory synthetic data.
   - HTTP/Kestrel tests cover missing/invalid identity, 401/403, request-body identity/ownership spoofing, cross-user and cross-tenant resource access, protected mock behavior, unsafe binding configuration, forwarded headers, and sensitive log redaction.
   - Known limitations remained: no production JWT provider; synthetic ownership; public health endpoint; reverse-proxy/forwarded-header support absent; loopback does not prevent a same-host proxy from exposing the listener; tool and MCP execution disabled.

6. **Disposition register**

   | Item | Architecture disposition | Implementation state | Verification state |
   |---|---|---|---|
   | No Boolean-only binding bypass; fail closed on unverifiable registrations | Accepted — ADR-0009 | Implemented in `ApiNetworkBindingPolicy` | Configuration-path security tests exist |
   | Trusted identity provenance and authoritative ownership lookup | Accepted — ADR-0009 | Implemented; ownership is in-memory | HTTP tests cover spoofing and cross-scope denial |
   | Authorization before model invocation | Accepted — ADR-0009 | Implemented at route and orchestrator boundaries | Tests verify model provider is not called for denied requests |
   | Production identity provider/JWT validation | Deferred to Milestone 1C design/review | Not implemented | No token validation tests can establish provider security yet |
   | Persistent ownership, reverse-proxy protection, tools/MCP | Deferred until separately designed and authorized | Not implemented | Not verified/available |
7. **Rationale**
   ADR-0009 records the required trusted services and authorization boundary, while the implementation tests verify fail-closed binding paths and request behavior. Loopback protects only the API listener; the security documentation warns that a same-host proxy can expose it. No evidence authorizes proxy exposure or production readiness.

8. **Implementation and verification evidence**
   - Commit `516787b80166f7e75cd83ddb623177a22c6f0686` (`security: harden trusted identity and network boundaries`, 2026-12-03).
   - [ADR-0009](../decisions/0009-trusted-identity-and-authorization.md), [ApiNetworkBindingPolicy.cs](../../src/AgentPlatform.Api/Security/ApiNetworkBindingPolicy.cs), [AgentPlatformApplication.cs](../../src/AgentPlatform.Api/AgentPlatformApplication.cs), and [AuthorizationTests.cs](../../tests/AgentPlatform.Api.Tests/Security/AuthorizationTests.cs).
   - Relevant test names include `Missing_identity_returns_401_and_does_not_call_mock_provider`, `Body_identity_and_ownership_fields_cannot_override_authenticated_identity_or_storage`, `Cross_user_and_cross_tenant_resource_access_returns_403`, `Unsafe_external_binding_is_rejected_by_host_composition`, and `Sensitive_token_and_identity_values_are_not_written_to_logs`.
   - The handoff records a .NET Release build with 0 warnings/0 errors and 36 API tests passed, 0 failed, 0 skipped. These are recorded historical results; they were not rerun while creating this review log.

9. **Known limitations**
   The validator shipped by default rejects every credential. Ownership data is synthetic/in-memory. `/api/health` is public. Loopback is not a full network boundary if a proxy or ingress exposes the listener. No reverse-proxy support, tool execution, or MCP execution exists.

10. **Outstanding questions and follow-up conditions**
    Replace the reject-all default only after Milestone 1C is approved, implemented, and verified. Keep the API loopback-only throughout Milestone 1C per ADR-0010. Persistent ownership, reverse-proxy support, and tool/MCP execution need their own designs and security review.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0008/0009; Milestones 1A and 1B; `ApiNetworkBindingPolicy.cs`; `AgentPlatformApplication.cs`; `AgentOrchestrator.cs`; `AuthorizationTests.cs`; security baseline and codex handoff.

12. **Review status**
    Recorded from accepted ADR, commit, source, tests, and handoff. The handoff's build/test results are historical evidence, not freshly verified in this task.

## REV-004 — Milestone 1C-A: authentication architecture

1. **Review ID, title, and date**
   REV-004 — Milestone 1C-A: authentication architecture — 2026-12-04.

2. **Scope**
   Choice of OIDC/JWT integration boundary, identity/claim mapping, authentication policy, startup configuration, and network-binding constraints. Authentication implementation, package installation, token acceptance, production issuer configuration, tools, and MCP were explicitly out of scope.

3. **Context and problem statement**
   Milestone 1C requires standards-based authentication without coupling the generic core to a provider or moving framework-specific identity types into application/domain contracts. The existing raw-token validator and custom request middleware were considered for the production path.

4. **Options and alternatives considered**
   - **Option A:** ASP.NET Core standard authentication/authorization middleware using JWT Bearer handling with OIDC discovery.
   - **Option B:** retain `IRequestIdentityValidator` and build a standards-based JWT/OIDC adapter around raw bearer tokens.
   - The proposal recommends A because the framework supplies standard validation, OIDC metadata and key-refresh behavior, and HTTP authentication outcomes with less custom security-sensitive code. Option B duplicates framework responsibilities and preserves a raw-token validation seam.

5. **Findings**
   - Preserve provider-neutral application identity/authorization contracts and keep framework/provider types in the HTTP adapter.
   - Proposed initial policy: one explicitly configured issuer and audience per deployment; exact issuer/audience checks; RS256 only; 60-second clock skew; explicit issuer-specific subject, tenant, and permission claim mappings; explicit permission allowlists; restart for configuration changes; reject-all default; loopback-only throughout Milestone 1C; no tool/MCP execution.
   - Self-contained JWTs do not give immediate revocation. Short token lifetimes reduce, but do not eliminate, the exposure window. Emergency issuer/key disablement needs a documented operator procedure.
   - The proposal has not enabled token acceptance, external binding, or implementation.

6. **Disposition register**

   | Item | Architecture disposition | Implementation state | Verification state |
   |---|---|---|---|
   | ASP.NET Core standard JWT Bearer/OIDC pipeline (Option A) | Open — recommended in Proposed ADR-0010; formal approval pending | Not implemented | Not verified by implementation tests |
   | Provider-neutral application identity/authorization contracts | Open for Milestone 1C implementation approval; existing contracts remain in current code | Existing scaffold implemented; proposed mapper/pipeline not implemented | Existing scaffold tests do not verify JWT behavior |
   | One issuer/audience, exact checks, RS256, 60-second skew, explicit mappings, immutable config | Open — proposed policy pending ADR approval | Not implemented | Acceptance matrix proposed, tests not run |
   | Loopback-only and reject-all default | Accepted current security constraint in ADR-0009; reaffirmed as a proposed Milestone 1C constraint in ADR-0010 | Current default remains reject-all/loopback | No Milestone 1C implementation to test |
   | Tool/MCP execution disabled | Accepted current boundary in ADR-0008/0009; reaffirmed in proposed ADR-0010 | Not implemented/enabled | Not applicable |
7. **Rationale**
   The framework pipeline is recommended to minimize custom JWT, signature, discovery, and key-rotation code. Application contracts remain provider-neutral. However, technical recommendation and user-proposed policy are not formal ADR approval: ADR-0010 remains Proposed, and implementation is not authorized by the review history.

8. **Implementation and verification evidence**
   - Commit `3968e3b1299ff2f7896cefeb7d444f5b61da26e1` (`docs: propose replaceable oidc authentication architecture`, 2026-12-04) added the initial proposal.
   - Commit `a1da80c75b17e693297e60eb4b14888cdcc2eeb8` (`docs: finalize proposed oidc authentication policy`, 2026-12-04) incorporated the proposed policy constraints while retaining Proposed status.
   - [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md) remains the authoritative decision record. [Standalone proposal review copy](oidc-jwt-authentication-proposal.md) is a separate review document, not an ADR.
   - No JWT code, package, authentication scheme, or new test was added by those documentation commits. No build/test evidence exists for JWT implementation.

9. **Known limitations**
   No production JWT validator or provider is configured; reject-all remains. The policy has no immediate JWT revocation guarantee. Exact deployment issuer, audience, claim names/value formats, and issuer-side key-removal SLA remain unresolved. Loopback does not protect against a same-host proxy; reverse-proxy support is absent.

10. **Outstanding questions and follow-up conditions**
    Obtain formal architectural approval of ADR-0010. Supply and review deployment issuer/audience, claim names/value formats, and emergency key-removal SLA. Only then consider implementation, with the ADR's local-key/JWKS, validation, claim, logging, endpoint-coverage, startup, and loopback tests. External binding requires a separate decision after Milestone 1C; no such binding is approved here.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0009/0010; Milestone 1C-A and Milestone 1C; `IRequestIdentityValidator.cs`; `RequestAuthenticationMiddleware.cs`; `AuthenticatedIdentity.cs`; `ApiNetworkBindingPolicy.cs`; security baseline; standalone OIDC/JWT proposal review copy.

12. **Review status**
    Architecture direction and policy remain Proposed/Open pending formal approval. Implementation is Not Implemented and Not Authorized. Verification is Not Run for JWT behavior.

## REV-005 — ADR-0010 OIDC/JWT proposal review findings

1. **Review ID, title, and date**
   REV-005 — ADR-0010 OIDC/JWT proposal review findings — 2026-12-04.

2. **Scope**
   Review of the proposed ASP.NET Core JWT Bearer/OIDC security contract, claims/permissions, endpoint policy coverage, test isolation, metadata trust, and emergency signing-key procedures. No implementation or ADR approval was in scope.

3. **Context and problem statement**
   ADR-0010 recommends a standard framework pipeline and captures high-level validation controls. The review identified additional settings, endpoint classification, claim semantics, operational guarantees, and tests that should be made explicit before implementation. The exact review was supplied in the current working-session task; it is not recorded as a formal ADR approval.

4. **Options and alternatives considered**
   Retain the Option A standard ASP.NET Core pipeline recommendation and strengthen its configuration/test contract; do not implement a custom validator or accept tokens in response to review findings. Detailed alternatives for each proposed control: **Historical rationale not recorded in available project evidence.**

5. **Findings**
   **Positive findings (recommendations, not approvals):**
   - Option A is the recommended direction.
   - Keep provider-neutral application identity and authorization contracts.
   - Retain one issuer/audience, exact validation, RS256, 60-second skew, issuer+subject identity, explicit mappings/allowlists, reject-all default, loopback-only binding, and disabled tools/MCP.

   **High-priority proposed revisions:**
   1. Specify JWT Bearer settings: disable inbound claim mapping, disable token saving, disable detailed authentication errors, require HTTPS metadata, and explicitly allowlist RS256.
   2. Define endpoint classification and verify effective authorization-policy coverage for every protected endpoint.
   3. Isolate test authentication more strongly from production composition.
   4. Define permission claim semantics precisely: exact matching, case sensitivity, malformed values, duplicates, and no implicit role expansion.
   5. Specify tenant-scoped behavior when a required tenant claim is absent.
   6. Strengthen OIDC metadata trust requirements and issuer mismatch handling.
   7. Correct emergency signing-key disablement wording: restart alone is not guaranteed immediate revocation; verify the compromised key is no longer trusted by active validation configuration.
   8. Add tests for endpoint coverage, metadata trust, production composition, claims, tenant isolation, and emergency key removal.

6. **Disposition register**

   **Initial disposition when REV-005 was recorded (historical):** the following findings were Open pending user review. This historical state is retained; the later disposition is recorded separately below.

   | Finding/recommendation | Architecture disposition | Implementation state | Verification state |
   |---|---|---|---|
   | Positive findings and Option A direction | Open at initial review | Not implemented | Not tested for JWT behavior |
   | Explicit JWT Bearer settings | Open at initial review | Not implemented | No corresponding implementation tests |
   | Endpoint classification and effective authorization coverage | Open at initial review | Not implemented for JWT pipeline | Existing route tests do not establish future endpoint coverage |
   | Test authentication isolation | Open at initial review | Not implemented for JWT composition | No production-composition JWT test |
   | Exact permission semantics and tenant requirements | Open at initial review | Not implemented | Existing scaffold tests are not JWT claim-mapping tests |
   | OIDC metadata trust and issuer mismatch handling | Open at initial review | Not implemented | No OIDC/JWKS tests |
   | Emergency signing-key procedure correction | Open at initial review | ADR-0010 had caveats about cached/served keys | No emergency key-removal test |
   | Additional endpoint/metadata/claims/tenant/emergency tests | Open at initial review | Not implemented | Not run |
   | Formal ADR approval | Open at initial review | No implementation authorization | Not applicable |

   **Later user disposition (2026-12-04):**

   > The user reviewed and approved all 13 recommendations as architecture requirements on 2026-12-04. This approval does not constitute formal approval of ADR-0010 or authorization to implement Milestone 1C.

   | # | Recommendation | Disposition |
   |---|---|---|
   | 1 | ASP.NET Core standard JWT Bearer pipeline | Accepted |
   | 2 | Disable inbound claim mapping | Accepted |
   | 3 | Disable token saving | Accepted |
   | 4 | Disable detailed authentication errors | Accepted |
   | 5 | Require HTTPS metadata | Accepted |
   | 6 | Explicit RS256 allowlist | Accepted |
   | 7 | Explicit endpoint authorization classification | Accepted |
   | 8 | Isolate test authentication from production | Accepted |
   | 9 | Exact permission matching and malformed-claim handling | Accepted |
   | 10 | Missing tenant claim on tenant-scoped resources | Accepted |
   | 11 | Stronger OIDC metadata trust validation | Accepted |
   | 12 | Emergency signing-key removal verification | Accepted |
   | 13 | Additional security and integration tests | Accepted |

   **Per-item rationale and implementation/verification implications:**

   | # | Rationale | Implementation status | Verification status |
   |---|---|---|---|
   | 1 | Use the framework authentication pipeline to avoid custom token parsing and validation. | Not implemented | Pending implementation and tests |
   | 2 | Preserve issuer claim names so only the explicit mapper determines identity and permissions. | Not implemented | Pending effective-options and claim-mapping tests |
   | 3 | Avoid retaining bearer credentials after validation. | Not implemented | Pending effective-options and token-retention tests |
   | 4 | Prevent validation details from leaking through authentication responses. | Not implemented | Pending response/error-detail tests |
   | 5 | Protect discovery and signing-key retrieval in transit. | Not implemented | Pending HTTPS metadata configuration and trust tests |
   | 6 | Prevent algorithm downgrade or acceptance of unapproved algorithms. | Not implemented | Pending valid RS256 and rejected-algorithm tests |
   | 7 | Ensure each endpoint is explicitly protected or intentionally anonymous, with effective policies on protected endpoints. | Not implemented | Pending endpoint inventory/coverage tests and anonymous health response checks |
   | 8 | Prevent test-only handlers from becoming a production authentication path. | Not implemented | Pending production service-registration and effective-scheme tests |
   | 9 | Avoid accidental privilege expansion through normalization, malformed values, duplicates, case folding, or implicit claim conversion. | Not implemented | Pending exact/case-sensitive mapping and malformed/duplicate claim tests |
   | 10 | A valid subject does not establish access to a tenant-scoped resource if the required tenant claim is absent or invalid. | Not implemented | Pending missing/invalid tenant and cross-tenant integration tests |
   | 11 | Bind metadata and keys to the configured HTTPS issuer and reject issuer mismatch/untrusted sources. | Not implemented | Pending simulated metadata/JWKS trust and issuer-mismatch tests |
   | 12 | Restart alone does not prove a compromised signing key is no longer trusted; verify active metadata/configuration across all instances and isolate service until then. | Not implemented | Pending emergency key-removal verification procedure and tests |
   | 13 | Exercise endpoint coverage, production composition, claim semantics, tenant isolation, metadata trust, and key removal at security boundaries. | Not implemented | Pending full integration/security test suite |

   For all 13 items: **Architecture disposition: Accepted. Implementation status: Not implemented. Verification status: Pending implementation and tests.** Deployment-specific issuer URL, API audience value, exact claim names/value formats, and issuer-side emergency key-removal SLA remain Open configuration/operational decisions, not reasons to reopen these architecture requirements.
7. **Rationale**
   These findings concern security-critical behavior that high-level settings alone do not guarantee. Explicit handler settings prevent implicit framework defaults from silently changing the contract; endpoint coverage and production/test separation prevent authentication gaps; exact mapping semantics prevent privilege expansion; metadata and key-removal checks limit trust ambiguity. The user later approved all 13 recommendations as architecture requirements on 2026-12-04. That approval does not formally approve ADR-0010 or authorize implementation; runtime behavior remains unchanged.

8. **Implementation and verification evidence**
   - Reviewed file: [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md), status Proposed.
   - Related existing tests: [AuthorizationTests.cs](../../tests/AgentPlatform.Api.Tests/Security/AuthorizationTests.cs). Its current methods cover the scaffold/security boundary; it does not contain JWT Bearer/OIDC metadata tests.
   - The supplied review disposition and subsequent user approval are recorded above: all 13 architecture recommendations are Accepted; formal ADR approval remains pending; implementation is not authorized; runtime behavior is unchanged.
   - No code, package, middleware, test, or runtime setting was changed by this review. No review-specific build or test was run.

9. **Known limitations**
   This review did not validate a running JWT pipeline because none is implemented. It did not prove framework defaults, metadata handling, endpoint authorization coverage, tenant claim semantics, or emergency key-removal behavior. Existing 36-test handoff evidence covers the prior identity/authorization scaffold, not the proposed OIDC/JWT implementation.

10. **Outstanding questions and follow-up conditions**
    The 13 review recommendations are Accepted as architecture requirements. Deployment-specific issuer URL, API audience value, exact claim names/value formats, and issuer-side emergency key-removal SLA remain Open configuration/operational decisions. After formal approval of ADR-0010, implementation must define effective handler options, endpoint classification/policy coverage, and verified key removal from active trust, then add local simulated discovery/JWKS and integration tests. The 2026-12-04 recommendation approval is not formal ADR approval and does not authorize implementation.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0010; Milestone 1C-A/1C; `Program.cs`; `AgentPlatformApplication.cs`; `ApiNetworkBindingPolicy.cs`; `RequestAuthenticationMiddleware.cs`; `AuthorizationTests.cs`; security baseline; OIDC/JWT proposal review copy.

12. **Review status**
    Findings and later disposition recorded. All 13 recommendations are Accepted as architecture requirements. ADR-0010 remains Proposed; implementation is Not Implemented and Not Authorized; verification is Pending implementation and tests. Deployment-specific configuration/operational questions remain Open.


## REV-006 — User revocation and multi-provider identity strategy

1. **Review ID, title, and date**
   REV-006 — User revocation and multi-provider identity strategy — 2026-12-04.

2. **Scope**
   Individual-user access after disabling an account at an identity provider, short-lived self-contained JWT behavior, the future need for provider-neutral access/revocation capability, and the long-term direction for multiple identity providers. Token denylist implementation, per-request user-status lookup, multiple providers in Milestone 1C, and authentication implementation were explicitly out of scope.

3. **Context and problem statement**
   The proposed Milestone 1C design uses short-lived access tokens and one issuer/audience per deployment. A user may be disabled after an access token has been issued, while the API validates that token locally. The architecture also needs a path to additional identity providers without changing application identity and authorization contracts.

4. **Options and alternatives considered**
   - Rely on short-lived access-token expiry for an already-issued self-contained JWT in Milestone 1C.
   - Add an immediate per-token denylist or per-request user-status lookup in Milestone 1C.
   - Keep those mechanisms out of Milestone 1C and leave a provider-neutral user access/revocation capability open for a later milestone.
   - Support one issuer/audience now, with a long-term direction to add multiple explicitly allowlisted providers through the authentication adapter.
   - Detailed provider-specific alternatives and operational service-level targets: **Historical rationale not recorded in available project evidence.**

5. **Findings**
   - Disabling a user at the identity provider prevents future authentication/token issuance and may revoke refresh sessions, depending on provider capabilities.
   - An already-issued self-contained JWT may remain valid until expiration. Short-lived access tokens reduce but do not provide immediate revocation. With the proposed 5–15-minute token target, residual access can last for the token's remaining lifetime; the configured 60-second validation clock skew may extend acceptance beyond its nominal expiration.
   - Do not add a token denylist or per-request user-status lookup in Milestone 1C.
   - A future provider-neutral user access/revocation capability remains open for a later milestone; its contract and operational semantics are not selected here.
   - Multiple identity providers are an accepted long-term architectural direction, but multiple issuers/providers are deferred for Milestone 1C. The first implementation stays at one configured issuer and audience per deployment.
   - Future providers must be explicitly allowlisted and carry issuer-specific audiences, signing keys, claim mappings, tenant rules, and permission mappings. Stable identity semantics remain `(issuer, subject)`. Provider expansion should extend the authentication adapter, not redesign application authorization contracts.

6. **Disposition register**

   | Recommendation | Disposition | Implementation status | Verification status |
   |---|---|---|---|
   | Short-lived access tokens (5–15 minutes) | Accepted | Not implemented | Pending issuer configuration and token-lifetime tests |
   | Immediate revocation of an already-issued individual-user JWT in Milestone 1C | Deferred | Not implemented; explicitly out of scope | No immediate-revocation mechanism or verification |
   | Future provider-neutral user access/revocation capability | Open | Not implemented; contract not selected | Pending future design and tests |
   | Multiple identity providers as a future architectural direction | Accepted | Not implemented | Pending future provider-adapter design and tests |
   | Multiple identity providers in Milestone 1C | Deferred; one issuer/audience per deployment remains the Milestone 1C limit | Not implemented | Milestone 1C tests must confirm the single-issuer constraint |
   | Provider-neutral identity and authorization contracts | Accepted | Existing contracts are present; future-provider behavior is not implemented | Existing scaffold tests do not verify multi-provider behavior |

7. **Rationale**
   Self-contained tokens are validated without a per-request identity-provider call, so disabling an account cannot guarantee that already-issued tokens immediately stop working. A 5–15-minute token target bounds the ordinary residual lifetime but is not a revocation mechanism and must be considered together with the 60-second clock skew. A denylist or user-status lookup would add runtime behavior and availability/security dependencies that are deliberately excluded from Milestone 1C. Keeping provider-neutral contracts while allowing future adapter expansion preserves the current abstraction boundary.

8. **Implementation and verification evidence**
   - [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md) documents the 5–15-minute target, one issuer/audience per deployment, 60-second skew, issuer-plus-subject identity, and self-contained JWT revocation limitations.
   - [Standalone OIDC/JWT proposal](oidc-jwt-authentication-proposal.md) mirrors the proposed authentication contract.
   - The current implementation still rejects all credentials and has no JWT, user revocation, or multi-provider implementation. Existing 36-test evidence in the handoff covers the prior identity/authorization scaffold, not these future behaviors. No implementation or tests were run for REV-006.

9. **Known limitations**
   No production identity provider or JWT validator is configured. An already-issued token may remain valid until expiry, potentially plus configured clock skew. Provider behavior for disabling accounts, refresh sessions, and key/token revocation varies. No provider-neutral access/revocation capability or multi-provider adapter exists.

10. **Outstanding questions and follow-up conditions**
    The future access/revocation capability is Open: define its provider-neutral semantics, required freshness, failure behavior, and whether it is needed before a later milestone uses persistent user data or long-lived sessions. The actual issuer's 5–15-minute token support and emergency operational behavior require deployment-specific review. Multi-provider implementation is deferred until a later milestone explicitly scopes issuer discovery/allowlisting, per-provider configuration, claim mapping, testing, and operational ownership. These open/deferred items do not reopen the Accepted architecture directions above.

11. **Related ADRs, milestones, code areas, and documentation**
    REV-004 and REV-005; ADR-0001 and ADR-0009/0010; Milestone 1C; `AuthenticatedIdentity.cs`; `IRequestIdentityValidator.cs`; authentication adapter boundary; [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md); [standalone OIDC/JWT proposal](oidc-jwt-authentication-proposal.md).

12. **Review status**
    Dispositions recorded. Short-lived tokens, the long-term multiple-provider direction, and provider-neutral identity/authorization contracts are Accepted architecture requirements. Immediate individual-user JWT revocation and multiple providers in Milestone 1C are Deferred. A future provider-neutral user access/revocation capability remains Open. These dispositions do not formally approve ADR-0010 or authorize implementation.

## REV-007 — OIDC/JWT remaining architecture decisions

1. **Review ID, title, and date**
   REV-007 — OIDC/JWT remaining architecture decisions — 2026-12-04. The user accepted these recommendations on 2026-12-04, subject to the refinements below.

2. **Scope**
   Individual-user revocation, deployment OIDC configuration and duplicate-claim semantics, emergency signing-key removal, future multi-provider identity, and loopback-only binding. No runtime implementation was authorized.

3. **Context and problem statement**
   REV-006 retained short-lived self-contained JWTs and deferred immediate revocation in Milestone 1C, while leaving future access/revocation design open. REV-007 distinguishes provider account state, provider session/token revocation, application access status, and an already-issued JWT. It makes the future direction operationally testable without expanding Milestone 1C.

4. **Options and alternatives considered**
   For revocation, options included short-lived offline JWTs, online introspection/status checks, shared application status, and token denylists. Online checks/denylists were deferred because of availability, latency, consistency, privacy, and operations costs. For providers, fixed allowlisted standard handlers or separate deployments preserve issuer isolation; a custom generalized resolver was not selected because it risks token-controlled trust and duplicates framework security behavior. Restart-only key recovery was rejected as insufficient proof.

5. **Findings and accepted requirements**
   - Retain the 5-to-15-minute access-token target. Short-lived tokens do not provide immediate revocation; an issued JWT may remain valid through its remaining lifetime and configured clock skew.
   - Distinguish IdP account status, IdP refresh-session/token revocation, application access status, and revocation of an already-issued JWT. Keep provider session revocation separate from application access disablement.
   - Immediate individual-JWT revocation, denylisting, introspection, and per-request user-status checks remain outside Milestone 1C. A provider-neutral application-user access-status capability is Accepted as a future direction; detailed design remains Open. Use validated `(issuer, subject)`, with business states `Enabled`, `Disabled`, and `Unknown`; unavailability is separate. Required checks fail closed if status is unestablished. Define freshness, maximum staleness, cache invalidation, fleet propagation, audit, recovery, privacy, and outage behavior before implementation.
   - Milestone 1C remains one issuer and one audience per deployment, with exact validation and explicit claim mapping. Use fixed configured HTTPS discovery and exact metadata-issuer validation; never allow token-controlled destinations. Do not require same-host `jwks_uri` universally; review/constrain off-origin trust.
   - Identical duplicate permission values deduplicate; malformed permission values grant nothing; conflicting duplicate singular claims such as subject or tenant reject identity.
   - Verify actual lifetimes against the 5-to-15-minute target. Do not add custom maximum-lifetime validation without a demonstrated security/provider requirement.
   - Emergency key removal requires removing instances from traffic, stopping/isolating while unverified, issuer-side disable/rotation, trusted metadata refresh, inspecting each active instance, proving old-key rejection and approved replacement-key acceptance, recording verification without secrets, and resuming only after every serving instance passes. Restart alone is never proof. Issuer-wide compromise keeps issuer trust disabled until independently re-established. SLA remains Open.
   - Multi-provider support is an Accepted long-term direction but Deferred in Milestone 1C. Future standard handlers use explicitly allowlisted issuers and isolated issuer-specific audiences, keys, metadata trust, claims, tenants, and permissions. Identity is `(issuer, subject)`; matching email, username, or subject never auto-links accounts. Linking requires separate proof-of-control, authorization, audit, and recovery design. Separate deployment remains a valid option.
   - Loopback-only is mandatory in Milestone 1C regardless of authentication registration. Forwarded headers/reverse proxies remain out of scope. Current trusted-auth registration exception and a test expecting external binding are an implementation gap. Tests must cover every supported listener path.

6. **Disposition register**

   | Item | Disposition |
   |---|---|
   | 5-to-15-minute access-token target | Accepted |
   | Immediate individual JWT revocation in Milestone 1C | Deferred |
   | Future provider-neutral application-user access-status capability | Accepted as future direction; detailed design Open |
   | Separation of IdP account status and application access status | Accepted |
   | Single issuer and audience in Milestone 1C | Accepted |
   | Exact issuer/audience and explicit claim validation | Accepted |
   | Duplicate and conflicting claim semantics | Accepted |
   | No unnecessary custom maximum-lifetime validation | Accepted |
   | Emergency key-removal per-instance verification | Accepted |
   | Emergency key-removal SLA | Open |
   | Multiple identity providers as future direction | Accepted |
   | Multi-provider implementation in Milestone 1C | Deferred |
   | No automatic cross-provider account linking | Accepted |
   | Separate deployment per provider remains valid | Accepted as future option |
   | Loopback-only regardless of authentication registration | Accepted; mandatory implementation requirement |

7. **Rationale**
   Offline JWT validation cannot observe user changes without online/shared status; short lifetime only bounds exposure. Separating application access status from IdP sessions preserves provider-neutral authorization. Claim conflict rules prevent ambiguous identity and privilege amplification. Per-instance key verification accounts for caches and fleet inconsistency; issuer compromise requires disabling the issuer. Fixed allowlists and issuer-qualified identities prevent token-controlled discovery and cross-provider collisions. Loopback remains required because authentication does not remove network exposure.

8. **Implementation and verification evidence**
   - [REV-007 review](oidc-jwt-remaining-decisions-review.md) contains the detailed analysis.
   - [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md) remains Proposed; [OIDC/JWT proposal review copy](oidc-jwt-authentication-proposal.md) is synchronized.
   - Repository inspection found no production JWT/OIDC, revocation, or multi-provider implementation. The network-binding exception remains in code/tests and is documented as a gap. No source/test behavior changed here.

9. **Known limitations**
   Provider revocation, metadata/JWKS topology, cache/last-known-good behavior, actual token lifetime, and key propagation require verification against the selected provider and exact library versions. No revocation freshness or emergency SLA is selected. The existing binding gap remains unresolved in code pending an authorized implementation task.

10. **Outstanding questions and follow-up conditions**
    Issuer/audience/claim values, provider lifetime behavior, library cache behavior, future status freshness/outage semantics, emergency SLA, and any linking need remain Open. Resolve and test unconditional loopback enforcement before Milestone 1C completion. Define the future status contract before implementing it; define provider onboarding/isolation before multi-provider work. These details do not change accepted directions.

11. **Related ADRs, milestones, code areas, and documentation**
    ADR-0009/0010; REV-005/006; Milestone 1C; `ApiNetworkBindingPolicy`; JWT Bearer/OIDC adapter; [review](oidc-jwt-remaining-decisions-review.md); [proposal](oidc-jwt-authentication-proposal.md).

12. **Review status**
    User acceptance recorded 2026-12-04. REV-007 dispositions are accepted as architecture requirements. ADR-0010 remains Proposed; no formal ADR approval or implementation authorization is implied.
## REV-008 — Formal approval of ADR-0010 and Milestone 1C scope

1. **Review ID, title, and date**
   REV-008 — Formal approval of ADR-0010 and Milestone 1C scope — 2026-12-04.

2. **Scope**
   Formal approval of ADR-0010 and authorization for the bounded single-issuer OIDC/JWT authentication implementation. This entry records the user's master execution authorization; it does not expand Milestone 1C.

3. **Context and decision**
   Following REV-005, REV-006, and REV-007, the user reviewed the synchronized ADR-0010 and readiness assessment and authorized proceeding. ADR-0010 status is now **Accepted**. Its standard ASP.NET Core JWT Bearer/OIDC design, single configured issuer/audience, exact validation, explicit provider-neutral claim mapping, loopback-only boundary, and accepted operational controls are binding for Milestone 1C.

4. **Bounded authorization**
   Authorization covers correcting loopback enforcement, selecting compatible dependencies, implementing the single-issuer standard handler and application identity mapping, local synthetic OIDC tests, and documentation of actual verified behavior. It does not authorize immediate token revocation, online status lookup, multiple-provider runtime, account linking, tools/MCP, reverse-proxy/external binding, or persistent ownership storage.

5. **Implementation gates and evidence**
   - Gate A: enforce loopback regardless of authentication registration and pass network regression tests before production authentication implementation.
   - Gate B: resolve compatible supported .NET 10 JwtBearer/IdentityModel packages and prove exact audience and duplicate-claim semantics against those resolved versions before relying on the mapper.
   - Tests must use a local simulated issuer with ephemeral keys and HTTPS metadata; production HTTPS metadata checks remain enabled.
   - Completion requires Release build, full relevant tests, effective-options verification, endpoint classification, listener-address inspection, log review, and `git diff --check`. If any criterion fails, report partial/blocked status rather than completion.

6. **Rationale**
   Formal ADR approval removes the prior governance blocker while keeping the implementation narrow. Network enforcement and actual library behavior remain technical gates, so authentication is not enabled until those controls are proven. Local issuer tests avoid real credentials/public IdP dependencies and preserve provider neutrality.

7. **Related records**
   REV-005, REV-006, REV-007; [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md); [readiness assessment](milestone-1c-implementation-readiness.md); [execution plan](../development/milestone-1c-oidc-jwt-execution-plan.md).

8. **Review status**
   ADR-0010 formally Accepted on 2026-12-04; bounded Milestone 1C implementation authorized. Runtime completion remains pending implementation and verification.
## REV-009 - Milestone 1C implementation gate findings

1. **Review ID, title, and date**
   REV-009 - Milestone 1C implementation gate findings - 2026-12-04

2. **Scope**
   Record verified network-binding hardening, selected JWT Bearer package resolution, and the blocking duplicate-claim behavior found before production authentication implementation.

3. **Context and decision**
   REV-008 authorized bounded Milestone 1C implementation after ADR-0010 was accepted. Gate A required unconditional loopback-only binding. Gate B required verification of the actual resolved JWT Bearer/IdentityModel APIs and preservation of duplicate singular claims without a custom parser.

4. **Findings**
   - Gate A is implemented: configured URL/environment/command-line/host/port/Kestrel paths are checked regardless of authentication registration. A Kestrel options guard is installed before configured listeners; programmatic non-loopback and non-IP endpoints fail closed, and replacing the guard is rejected. The authorization/network integration suite passed 28 tests, including actual loopback listener address assertions.
   - The selected direct package is `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15, matching the installed .NET/ASP.NET Core 10.0.15 servicing runtime. NuGet restore succeeded; the package resolves `Microsoft.IdentityModel.*` and `System.IdentityModel.Tokens.Jwt` to 8.19.2.
   - Signed raw JWTs with repeated `sub`, tenant, and permission JSON property names were validated using both resolved standard IdentityModel handlers. `JsonWebTokenHandler` and `JwtSecurityTokenHandler` expose only the last value; the conflicting earlier value is absent from the authenticated claims projection. The tests pass by asserting this observed collapse.

5. **Disposition and blocker**
   - Unconditional loopback enforcement: Accepted architecture requirement; implemented and verified.
   - Standard JWT Bearer package selection: Accepted implementation choice; package resolved and pinned.
   - Conflicting duplicate subject/tenant claim rejection: remains an Accepted requirement, but implementation is **Blocked**. No standard-handler-compatible fail-closed approach has been established. Do not add a custom JWT parser or proceed with authentication mapping until the blocker is resolved and the approach is approved.
   - No JWT Bearer production scheme, claim mapper, synthetic OIDC issuer, or token acceptance was added. Reject-all remains the current runtime behavior.

6. **Verification evidence**
   `AuthorizationTests` focused group: 28 passed. Duplicate claim behavior group: 3 passed, demonstrating collapse with the exact resolved IdentityModel 8.19.2 libraries. API Release build passed with 0 warnings and 0 errors; the full API suite passed 43 tests (0 failed, 0 skipped). `git diff --check` was run for the final tracked diff; untracked documents were reviewed separately.

7. **Related records**
   REV-005, REV-006, REV-007, REV-008; ADR-0010; [Milestone 1C readiness assessment](milestone-1c-implementation-readiness.md); [execution plan](../development/milestone-1c-oidc-jwt-execution-plan.md).

8. **Review status**
   Gate A is complete. Gate B is blocked on duplicate singular claim handling. The Milestone 1C implementation is partial and must not be described as complete or production ready.

## REV-010 - Milestone 1C Gate B resolution and implementation verification

1. **Review ID, title, and date**
   REV-010 - Milestone 1C Gate B resolution and implementation verification - 2026-12-04.

2. **Scope**
   Record the standard-handler-compatible duplicate-claim integrity solution and the bounded single-issuer implementation completed under REV-008 authorization. This entry supplements, but does not rewrite, the historical Gate B finding in REV-009.

3. **Gate B finding and disposition**
   IdentityModel 8.19.2 still collapses repeated raw JSON property names to the last value in its validated principal. To retain the accepted rejection rule without replacing standard JWT validation, the API now uses `JwtBearerEvents.OnTokenValidated` after cryptographic/issuer/audience/lifetime validation, reads `TokenValidatedContext.SecurityToken` as `JsonWebToken`, and inspects `EncodedPayload` with `Base64UrlEncoder` and `Utf8JsonReader`. The narrow check detects top-level duplicate configured subject/tenant names, including escaped equivalents; permits identical duplicate values; rejects conflicting/non-string/malformed singular claims; requires subject and not-before; ignores nested objects as claims; and fails closed when the original payload is unavailable or token type unsupported. Application identity is established only after this check and the mapper succeed. No custom JWT signature/parser/metadata implementation was added.

4. **Additional implementation decisions and evidence**
   - Standard ASP.NET Core JwtBearer 10.0.15 with resolved IdentityModel 8.19.2 performs token validation and OIDC discovery. Exact issuer/audience, RS256, required expiration/not-before, 60-second skew, HTTPS metadata, disabled inbound mapping/token saving/error details, token-id logging off, and immutable startup configuration are asserted in tests.
   - The backchannel restricts HTTPS metadata/JWKS requests to the configured issuer origin and disables redirects. Discovery issuer and JWKS origin are rechecked before mapping.
   - Missing OIDC configuration uses an explicit `RejectAll` ASP.NET authentication scheme. Partial/invalid configuration fails startup. A test-injected raw validator cannot override the default scheme.
   - The local HTTPS issuer tests exact audience behavior, malformed/outage metadata, wrong metadata issuer, off-origin JWKS blocking, signature/lifetime/algorithm failures, claim and permission mapping, request-body spoofing, resource scope, endpoint classification, logs, and key rotation/removal.
   - Key lifecycle test evidence shows a known removed key may remain accepted by an instance's cached metadata. A new instance fetched after removal rejects the old key and accepts the replacement. This is a cache limitation, not an emergency SLA; every active instance must be independently verified.

5. **Dispositions and remaining limits**
   - Gate A loopback-only binding: Accepted requirement, implemented and still unconditional with OIDC configured.
   - Gate B fail-closed duplicate subject/tenant handling: Accepted requirement, implemented and covered by the actual JwtBearer pipeline tests.
   - Same-origin HTTPS JWKS policy for this implementation: Accepted hardening constraint; off-origin metadata destinations are rejected. Any future expansion requires review.
   - Deployment issuer/audience/claim values and real provider behavior: Open; none are supplied or configured in this repository.
   - Immediate individual-JWT revocation and multi-provider runtime: Deferred; short-lived tokens do not provide immediate revocation.
   - Persistent resource ownership, reverse-proxy support, tool execution, MCP execution, and production readiness: remain out of scope or incomplete.

6. **Verification**
   Focused OIDC/JWT integration group: 53 passed, 0 failed, 0 skipped. Final API Release build: 0 warnings, 0 errors. Full API suite: 109 passed, 0 failed, 0 skipped. Both restores are up to date; transitive IdentityModel dependencies resolve to 8.19.2. The synthetic issuer test token lifetime is five minutes; actual provider-issued lifetime remains unverified. Final `git diff --check` result is recorded in the completion report. No commit, push, merge, or PR is part of this implementation run.

7. **Related records**
   REV-005 through REV-009; [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md); [proposal review copy](oidc-jwt-authentication-proposal.md); [readiness assessment](milestone-1c-implementation-readiness.md); [execution plan](../development/milestone-1c-oidc-jwt-execution-plan.md).

8. **Review status**
   Gate A and Gate B are implemented and verified. Milestone 1C implementation remains partially complete because no deployment-specific provider configuration is supplied and production operations/ownership/network boundaries are not established. No production-readiness claim follows.

## Maintaining the Architecture Review History

1. Every substantial architecture, security, integration, or engineering review receives a new chronological review entry.
2. New entries are appended; historical entries are not rewritten.
3. Every review receives a unique REV identifier.
4. Recommendations must be explicitly classified using the disposition model: Accepted, Rejected, Deferred, Open, or Superseded.
5. The review log records both what was done and what was deliberately not done.
6. Decisions that become formal architecture decisions must be cross-referenced to ADRs.
7. Changes to previous decisions must have a new review entry and a supersession link.
8. Deferred items must be revisited when their stated conditions are met.
9. Important implementation evidence must be recorded, including repository paths, commits, tests, builds, and verification results where available.
10. The review log is the historical reasoning record; ADRs remain the formal architecture decision records; the roadmap remains the milestone and delivery tracker; the Codex handoff remains the operational continuity document.

Do not duplicate full ADRs or security documents here. Summarize review reasoning and link to the authoritative source. Preserve old review conclusions even when later reviews disagree; record the change in a new entry and mark the old disposition Superseded only with an explicit link to the superseding review/ADR.

## REV-010 — Keycloak 26 claim-integrity interoperability correction (2026-12-05)

### Finding

Read-only inspection of the live `agent-platform-web` client found no default `basic` scope or direct `sub` protocol mapper. Its default scopes were `agent-platform-api`, `profile`, and `email`. The API requires a non-empty `sub`, so the client configuration did not guarantee a claim the API contract requires. The live API/client mappers for audience, `tenant_id`, and `app_permissions` were inspected by claim/attribute names only; no token contents were retrieved or recorded.

The API also rejected a validated `JsonWebToken` when `ValidFrom` was `DateTime.MinValue`, treating optional `nbf` absence as a claim-integrity failure. RFC 7519 makes `nbf` optional, and Keycloak 26.8 release notes document that `nbf` may be absent. The generic error event did not identify which condition fired on the reported token; token payload was not decoded. Both compatibility defects were corrected.

### Resolution

- The realm import defines `agent-platform-subject` with Keycloak `oidc-sub-mapper` and attaches it as a default scope to `agent-platform-web` and the realm default client-scope set.
- A targeted live Admin API update created/attached this scope and verified the association. No user, password, role, or permission data was changed.
- The API continues to require `exp`, enforce lifetime validation, and validate `nbf` when present. The `nbf` presence precheck was removed. Subject presence and duplicate `sub` / `tenant_id` integrity checks remain enforced.
- Issuer, audience, signature, RS256, tenant mapping, explicit `app_permissions`, and no-role-expansion behavior remain unchanged.

### Verification and remaining evidence

Full API suite: 126 passed, 0 failed, 0 skipped. Release build: 0 warnings, 0 errors. Synthetic tests cover missing optional `nbf`, future `nbf`, missing `exp`, missing `sub`, and conflicting duplicate singular claims. The live scope association was read-after-write verified. A fresh browser token and live protected `/api/user` response after the change remain pending. The test tokens are synthetic and no live JWT values or sensitive claim contents were logged.

See [ADR-0010](../decisions/0010-replaceable-oidc-authentication.md), the [troubleshooting guide](../local-keycloak-troubleshooting.md), and the [validation checklist](../local-keycloak-validation-checklist.md).