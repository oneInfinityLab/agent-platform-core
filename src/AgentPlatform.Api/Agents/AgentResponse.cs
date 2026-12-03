namespace AgentPlatform.Api.Agents;

public sealed record AgentResponse(
    string Message,
    string ModelProvider,
    DateTimeOffset CreatedAt);
