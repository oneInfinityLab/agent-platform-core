# ADR-0008: Define the tool registry and execution boundary

- Status: Accepted
- Date: 2026-12-03

## Context

The architecture includes a tool registry and an MCP integration boundary, but the API currently has no authentication or authorization. Tool discovery must not create execution permission. The security baseline requires explicit schemas, permission requirements, side-effect classification, timeouts, bounded execution, and server-side authorization.

## Decision

- Register tool definitions explicitly. Each definition records a stable identifier, version, purpose, input schema, required permission, side-effect classification, timeout, and input/output bounds.
- Validate tool definitions when registered and validate all arguments against the registered schema and bounds before invocation. Reject unknown tools and unknown or oversized arguments.
- The initial validator supports a constrained JSON Schema profile: an object root, declared properties, required fields, additionalProperties false, scalar string/integer/number/boolean properties, and arrays of scalar values with maxItems. It supports string length and numeric range constraints. Unsupported keywords, nested objects, and other schema constructs are rejected; this is not a general-purpose JSON Schema implementation.
- Treat registry discovery as descriptive metadata only. A listed, discovered, or model-selected tool is not thereby executable.
- Keep invocation behind an internal server-side boundary. Before each invocation, establish trusted authentication context and authorize the requested operation against the relevant user, tenant, and resource. Deny by default.
- Do not expose a tool invocation endpoint or enable tool execution until authentication and server-side authorization are implemented and tested.
- Treat MCP-discovered tools as untrusted candidates. An operator or application configuration must explicitly approve and register a capability before it can be considered for execution; MCP discovery alone never grants permission.
- Enforce per-tool timeouts, cancellation, concurrency limits, payload bounds, and bounded outputs. Apply outbound network restrictions in adapters.
- Classify tools as read-only, reversible write, or irreversible/consequential. Mutations require the applicable user confirmation and idempotency controls; a model response cannot supply authorization or user confirmation.
- Return bounded, sanitized errors to callers and keep sensitive tool arguments/results out of default logs.

## Consequences

- The first implementation increment may add registry definitions and validation without an execution endpoint.
- Tests must cover duplicate identifiers, invalid definitions and arguments, unknown tools, authorization denial, timeout/cancellation, resource bounds, and side-effect policy.
- The first executable tool must remain unavailable until server-side authorization and its tests are in place.
- MCP integration can populate candidate metadata only; approval and execution policy remain owned by the application.
- This decision does not add a model, MCP, or vendor-specific dependency to the generic core.

## Implementation status update (2026-12-05)

The authentication and server-side authorization prerequisite is now implemented and tested for one compiled-in, read-only synthetic catalog tool. That narrow capability is exposed at `/api/tools/invoke`; general or dynamically discovered tool execution remains disabled. The local MCP JSON-RPC subset only advertises the allowlisted catalog capability and requires explicit same-tenant administrator approval before a single call. It does not change the ADR's rule that discovery alone never grants permission.