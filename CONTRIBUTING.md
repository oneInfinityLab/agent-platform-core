# Contributing

Thank you for contributing to Agent Platform Core.

## Principles

1. Keep the core provider-neutral and cloud-independent.
2. Prefer explicit interfaces and adapters over provider-specific conditionals.
3. Treat security, authorization, privacy, tests, and documentation as part of feature completion.
4. Treat model output as untrusted data. Never execute generated HTML, JavaScript, shell, SQL, or arbitrary code.
5. Add tests for authorization boundaries, validation, and failure paths.
6. Preserve compatibility for published contracts or document deliberate version changes.

## Before opening a pull request

- Read the [system architecture](docs/architecture/system-overview.md).
- Read the [security baseline](docs/security/security-baseline.md).
- Add/update an ADR for consequential design changes.
- Include tests and update documentation.
- Run formatting, build, tests, dependency scans, and secret scans available for the affected projects.
- Confirm no secrets, customer content, internal endpoints, or proprietary data are included.

## Scope boundaries

Azure-specific integrations and organization-specific business logic belong in optional adapters or the future enterprise implementation, not in the generic core. OpenUI evaluation belongs in the separate future OpenUI repository. Do not add an OpenUI runtime dependency here without an explicit architecture decision.
