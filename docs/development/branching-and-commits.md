# Branching and commit conventions

This repository uses `main` for the stable baseline and releases, and `develop` as the integration branch for ongoing work. The `develop` branch was initialized from `main`; ordinary development must not commit directly to `main`.

## Branch workflow

1. Start from the latest `develop`.
2. Create one short-lived branch for a focused change, using one of these prefixes:
   - `feature/<short-description>` — new capability
   - `bugfix/<short-description>` — functional correction
   - `security/<short-description>` — security improvement
   - `docs/<short-description>` — documentation
   - `chore/<short-description>` — maintenance, configuration, or tooling
3. Keep the branch focused, rebase or update it from `develop` as needed, and open a pull request back to `develop`.
4. Review the change, run the applicable checks, and merge it into `develop`.
5. Promote reviewed, release-ready changes from `develop` to `main` through a pull request. Protect `main` from direct development commits.
6. Delete short-lived branches after merge.

Use lowercase words separated by hyphens in the description. Examples:

```text
feature/agent-runtime
bugfix/tool-timeout
security/tool-authorization
docs/branching-workflow
chore/ci-pipeline
```

Do not create permanent branches for the five work categories. Create a branch only when there is work to do.

## Commit messages

Use Conventional Commit headers:

```text
<type>[(optional-scope)]: <imperative summary>
```

Use these types:

| Type | Use |
|---|---|
| `feat` | Add user-visible or platform capability |
| `fix` | Correct a defect |
| `security` | Improve security or address a vulnerability |
| `docs` | Add or change documentation |
| `refactor` | Restructure code without changing behavior |
| `test` | Add or change tests |
| `chore` | Maintenance that does not fit another type |
| `build` | Change build tooling, dependencies, or build configuration |

Keep the summary concise and specific. Use the optional scope when it clarifies the affected area. Add a body for useful context and a footer for references or breaking changes. Mark a breaking change with `!` after the type/scope or a `BREAKING CHANGE:` footer.

Examples:

```text
feat(runtime): add agent runtime abstraction
fix: handle invalid tool arguments
security(mcp): enforce tool authorization
docs: document branching and commit conventions
refactor(providers): decouple model provider
test(genui): validate component schemas
chore: configure development tooling
build: pin frontend dependency versions
```

## Project boundaries

Branching and commit conventions do not change the project architecture. Keep this repository public, Apache-2.0 licensed, and provider-neutral. The project direction remains React + TypeScript + Vite, .NET 10, Semantic Kernel behind an abstraction, an MCP boundary, and custom schema-driven GenUI. Do not add an OpenUI dependency or Azure-specific core dependency. OpenUI integration and Solutions Advisory remain future, separate repositories; do not create them as part of this workflow.
