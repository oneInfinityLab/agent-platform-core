using System.Collections.Frozen;
namespace AgentPlatform.Api.Security;

/// <summary>Provider-neutral identity established by a trusted server-side validator.</summary>
public sealed class AuthenticatedIdentity
{
    public AuthenticatedIdentity(string userId, IEnumerable<string> permissions, string? tenantId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A stable user identifier is required.", nameof(userId));
        if (permissions.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Permissions cannot be empty.", nameof(permissions));
        UserId = userId;
        TenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;
        Permissions = permissions.ToFrozenSet(StringComparer.Ordinal);
    }

    public string UserId { get; }
    public string? TenantId { get; }
    public IReadOnlySet<string> Permissions { get; }
}
