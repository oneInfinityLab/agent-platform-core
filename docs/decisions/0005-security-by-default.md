# ADR-0005: Security-by-default baseline

- Status: Accepted
- Date: 2026-12-03

## Context
The platform may connect to sensitive tools and knowledge sources. A public/open-source deployment must not assume a trusted network or rely on UI controls to enforce security.

## Decision
Establish security boundaries in generic core: server-side authentication context, authorization at every data/tool boundary, allowlisted tools, validated schemas, secret-provider abstractions, redacted telemetry, safe outbound network configuration, and dependency/supply-chain checks.

## Consequences
- Security tests are part of feature completion.
- Retrieved content and tool output are untrusted data, not instructions.
- Browser never receives provider secrets.
- This baseline does not establish compliance or replace deployment-specific assessment.
