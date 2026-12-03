# ADR-0007: Upgrade the backend to .NET 10 LTS

- Status: Accepted
- Date: 2026-12-03
- Supersedes: The .NET 8 backend target in [ADR-0006](0006-initial-technology-direction.md)

## Context

ADR-0006 selected .NET 8 before implementation. .NET 8 reached end of support on November 10, 2026. The executable API skeleton is being established after that date, so beginning on an unsupported runtime would miss security and servicing updates.

## Decision

Target .NET 10 LTS for the backend API. The API project must use `net10.0`, and local setup instructions must require the .NET 10 SDK.

.NET 10 is an LTS release supported through November 2028 according to the [official .NET support policy](https://learn.microsoft.com/en-us/dotnet/core/releases-and-support).

## Consequences

- The API requires the .NET 10 SDK to build and run.
- Semantic Kernel and other future packages must be checked for .NET 10 compatibility when introduced.
- This changes only the backend framework target. React + TypeScript + Vite, Semantic Kernel behind an abstraction, provider neutrality, the MCP boundary, and custom schema-driven GenUI remain unchanged.
