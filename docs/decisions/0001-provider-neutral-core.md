# ADR-0001: Provider-neutral core with optional adapters

- Status: Accepted
- Date: 2026-12-03

## Context
The platform must support open/self-hosted deployment and a later enterprise deployment using approved cloud services. Hard-wiring Azure or a specific model provider into core would reduce portability.

## Decision
Keep application use cases and core contracts provider-neutral. Model, storage, identity, retrieval, monitoring, and hosting integrations are adapters. Azure-specific capabilities are optional and not required to build or run generic core.

## Consequences
- Core needs explicit interfaces and contract tests.
- Provider-specific packages live in adapter projects.
- Local development needs mock/local adapters.
- Enterprise deployments still require configuration, security review, and operational controls.
