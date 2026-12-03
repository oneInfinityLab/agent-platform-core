using System.Text.Json;

namespace AgentPlatform.Api.Tools;

public sealed record ToolDefinition(
    string Id,
    string Version,
    string Purpose,
    JsonElement InputSchema,
    string RequiredPermission,
    ToolSideEffect SideEffect,
    TimeSpan Timeout,
    int MaxInputBytes,
    int MaxOutputBytes);