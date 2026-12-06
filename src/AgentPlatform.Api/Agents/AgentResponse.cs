namespace AgentPlatform.Api.Agents;

public sealed record AgentResponse(
    string Message,
    string ModelProvider,
    DateTimeOffset CreatedAt,
    string? ConversationId = null,
    string? ModelVersion = null,
    string? PromptVersion = null,
    int? PromptTokens = null,
    int? CompletionTokens = null,
    long? LatencyMs = null);
