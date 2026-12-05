using System.Text.Json;

namespace AgentPlatform.Api.Tools;

public sealed record McpApprovalRequest(string ToolId, JsonElement Arguments, string? ConversationId = null);
public sealed record McpApprovalResponse(string ApprovalId, string Status);
public sealed record McpApprovalDecision(string ApprovalId);
public sealed record McpJsonRpcRequest(string Jsonrpc, JsonElement Id, string Method, JsonElement Params);
public sealed record McpApprovalSummary(string ApprovalId, string ToolId, string Status, DateTimeOffset ExpiresAt, string? RequesterLabel = null);
