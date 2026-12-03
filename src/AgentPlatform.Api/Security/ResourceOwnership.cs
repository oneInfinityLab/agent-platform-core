namespace AgentPlatform.Api.Security;

/// <summary>Ownership data returned by trusted application storage.</summary>
public sealed record ResourceOwnership(string ResourceType, string ResourceId, string OwnerUserId, string? TenantId);
