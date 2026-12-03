# ADR-0004: Three-repository evolution strategy

- Status: Accepted
- Date: 2026-12-03

## Context
The project has three related outcomes: generic open-source foundation, OpenUI-integrated variant, and company-specific enterprise implementation. They should share architecture without mixing dependencies or sensitive data.

## Decision
1. This repository, `agent-platform-core`, is the generic provider-neutral foundation.
2. A future `agent-platform-openui` repository will integrate/evaluate OpenUI separately.
3. A future `solutions-advisory-copilot` repository will derive from this core and add organization-approved enterprise/Azure integrations.

Do not create the Solutions Advisory repository during initial work.

## Consequences
- Keep generic interfaces reusable and document extension points.
- Never put company documents, customer data, internal endpoints, proprietary configuration, or credentials in this public repository.
- Define a controlled extraction/upgrade strategy before enterprise divergence.
