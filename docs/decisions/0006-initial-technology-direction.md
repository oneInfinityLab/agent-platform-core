# ADR-0006: Initial technology direction

- Status: Accepted; validate package support during implementation
- Date: 2026-12-03

## Context
The project needs a maintainable full-stack foundation aligned with existing .NET experience while preserving provider neutrality.

## Decision
- Frontend: React + TypeScript + Vite.
- Backend: .NET 8 Web API.
- Agent orchestration: Semantic Kernel behind an internal abstraction.
- MCP: independent integration boundary.
- GenUI: custom schema-driven renderer.
- AI: pluggable model-provider interface.
- Storage: provider-neutral contracts and local development implementation.

## Consequences
- Pin package versions when implementation begins and validate support lifecycle.
- Avoid exposing Semantic Kernel types across public API contracts.
- Keep Azure SDK references in optional adapters only.
- Revisit choices if licensing, support, security, or compatibility constraints emerge.
