namespace AgentPlatform.Api.Security;

public sealed record ResourceScope(string ResourceType, string ResourceId, string OwnerUserId, string? TenantId = null);
