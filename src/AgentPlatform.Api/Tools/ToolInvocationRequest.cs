using System.Text.Json;

namespace AgentPlatform.Api.Tools;

public sealed record ToolInvocationRequest(string ToolId, JsonElement Arguments, string? ConversationId = null);
public sealed record ToolInvocationResponse(string ToolId, JsonElement Result);
