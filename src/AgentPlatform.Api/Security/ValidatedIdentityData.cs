using System.Collections.Frozen;

namespace AgentPlatform.Api.Security;

/// <summary>Identity claims returned only after a credential validator accepts the request credential.</summary>
public sealed class ValidatedIdentityData
{
    public ValidatedIdentityData(string userId, IEnumerable<string> permissions, string? tenantId = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A stable user identifier is required.", nameof(userId));
        ArgumentNullException.ThrowIfNull(permissions);
        if (permissions.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Permissions cannot be empty.", nameof(permissions));
        UserId = userId;
        TenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;
        Permissions = permissions.ToFrozenSet(StringComparer.Ordinal);
    }

    public string UserId { get; }
    public string? TenantId { get; }
    public IReadOnlySet<string> Permissions { get; }
}
