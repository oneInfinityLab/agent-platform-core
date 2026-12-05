namespace AgentPlatform.Api.Agents;

public sealed record AgentRequest(string Message, string? ResourceId = null, string? ConversationId = null);
