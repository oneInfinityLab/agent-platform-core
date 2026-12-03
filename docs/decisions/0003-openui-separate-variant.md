# ADR-0003: Evaluate OpenUI in a separate repository

- Status: Accepted
- Date: 2026-12-03

## Context
OpenUI is a candidate GenUI renderer. Its package/runtime behavior and enterprise threat model require independent evaluation. Generic core should not be coupled to a renderer before that evaluation.

## Decision
Do not add OpenUI as a dependency here initially. Evaluate and integrate it in a separate future repository against the renderer-neutral GenUI contract.

## Consequences
- Core contracts must not encode OpenUI-specific syntax.
- The OpenUI variant will pin and review exact packages and versions.
- Security review must cover runtime, tool bridge, telemetry, dependencies, and deployment.
- Custom schema-driven renderer remains the initial path.
