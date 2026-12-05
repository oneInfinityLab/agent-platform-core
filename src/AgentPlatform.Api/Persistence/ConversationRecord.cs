namespace AgentPlatform.Api.Persistence;

public sealed record ConversationMessage(string Role, string Content, DateTimeOffset CreatedAt);
public sealed record ToolExecutionRecord(string ToolId, string Outcome, DateTimeOffset CreatedAt);
public sealed record ConversationRecord(string Id, string OwnerUserId, string? TenantId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<ConversationMessage> Messages, IReadOnlyList<ToolExecutionRecord>? ToolExecutions = null);
