# ADR-0013: Reverse-Proxy Hosting and ForwardedHeaders Policy

- **Status:** Accepted (Policy Contract — Loopback remains enforced until opt-in proxy mode is implemented)
- **Date:** 2026-12-13

## Context
Today, `ApiNetworkBindingPolicy` unconditionally enforces loopback-only binding (`127.0.0.1` / `[::1]`) so the local API cannot be accidentally exposed to a LAN or public interface without TLS termination and ingress controls.

When deploying `agent-platform-core` or downstream Track 3 applications (`solutions-advisory-copilot`) into containers, Kubernetes Ingress, Azure Container Apps, or Azure App Service, TLS is terminated at a reverse proxy or gateway that forwards traffic to the ASP.NET Core container over a private cluster network.

Naive reverse-proxy configurations create high-severity vulnerabilities:
1. **Header spoofing (`X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host`):** Accepting forwarded headers from arbitrary peers allows callers to forge client IPs (bypassing rate limits/audit logs) or downgrade scheme checks.
2. **Unbounded proxy hops (`ForwardLimit = null`):** Allows spoofed intermediate hops to poison the proxy chain.
3. **Accidental public container exposure:** Relaxing loopback checks without explicit deployment-mode opt-in can weaken local developer defaults.

## Decision
1. **Loopback remains the zero-configuration default.** Unconfigured hosts MUST continue enforcing `ApiNetworkBindingPolicy` loopback-only binding.
2. **Explicit opt-in proxy mode (`Hosting:ReverseProxy:Enabled = true`)** is required before relaxing loopback binding in container/cloud deployments, and MUST fail closed at startup unless all of the following are satisfied:
   - **Pinned trusted proxies:** `Hosting:ReverseProxy:KnownProxies` (exact IP addresses) or `Hosting:ReverseProxy:KnownNetworks` (explicit CIDR blocks) MUST be non-empty. Wildcards (`0.0.0.0/0`, `::/0`) are forbidden.
   - **Strict hop limit:** `ForwardedHeadersOptions.ForwardLimit` MUST be set to `1` (or an explicitly reviewed small integer `<= 2` when behind a documented two-tier CDN + Ingress chain).
   - **Minimal header set:** Only `ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto` are processed by default (`X-Forwarded-Host` remains disabled unless `AllowedHosts` is pinned to explicit FQDNs).
   - **Middleware ordering:** `UseForwardedHeaders()` MUST execute first in the pipeline, before `ApiDiagnosticsMiddleware`, CORS, Authentication, and Authorization.
   - **Mandatory TLS at ingress:** `X-Forwarded-Proto` must be `https` for non-health endpoints in Production, and `Authentication:Oidc:RequireHttpsMetadata` remains unconditionally `true`.

## Consequences
- **Local developers** keep strong fail-closed loopback protection automatically.
- **Enterprise cloud deployments** (Kubernetes, Azure App Service, Container Apps) have a clear, auditable security contract to implement and verify with automated spoofing tests before going live.
- **No weakening of core invariants:** `RejectAll` default, RS256-only OIDC, SQL-level tenant isolation, and allowlisted GenUI remain unchanged regardless of ingress topology.
