# ADR-0002: Schema-driven GenUI with a component allowlist

- Status: Accepted
- Date: 2026-12-03

## Context
The platform requires dynamic, task-appropriate Generative UI. Executing arbitrary model-generated markup or code creates an unacceptable security and maintenance boundary.

## Decision
Use versioned structured GenUI schemas rendered through an explicit component registry. Validate payloads server-side and client-side. The first renderer is custom and schema-driven. Model output is data, not executable code.

## Consequences
- New components require schema, renderer, accessibility, and security tests.
- Unsupported components degrade to safe text.
- Tool execution remains a separate server-authorized operation.
- Renderer implementations remain replaceable.
