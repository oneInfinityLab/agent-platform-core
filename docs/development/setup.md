# Development Setup

## Current status
The repository currently contains the project charter and architecture/security documentation. The executable application skeleton is the next milestone; commands will be added with the initial code implementation.

## Planned prerequisites
- Git.
- Node.js LTS and npm.
- .NET 8 SDK.
- Local model endpoint, hosted model API, or mock provider.
- Optional container runtime when local infrastructure is introduced.

## Local development principles
- Use synthetic data only.
- Keep secrets in user secrets or ignored local environment files.
- Do not commit local configuration, tokens, logs, prompts, or customer documents.
- Start with mock adapters so tests run without external provider access.
- Pin dependencies and SDK versions when implementation begins.

## Planned workflow
1. Clone the repository.
2. Review architecture and security baseline.
3. Configure a local model provider or mock.
4. Start API and frontend.
5. Run unit, integration, contract, and security tests.
6. Use only explicitly registered tools.

Executable commands will be documented in the first code-bearing milestone.
