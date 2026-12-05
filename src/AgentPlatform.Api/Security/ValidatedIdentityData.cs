using System.Collections.Frozen;

namespace AgentPlatform.Api.Security;

/// <summary>Identity claims returned only after a credential validator accepts the request credential.</summary>
public sealed class ValidatedIdentityData
{
    public ValidatedIdentityData(
        string userId,
        IEnumerable<string> permissions,
        string? tenantId = null,
        string? issuer = null,
        string? subject = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A stable user identifier is required.", nameof(userId));
        ArgumentNullException.ThrowIfNull(permissions);
        if (permissions.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Permissions cannot be empty.", nameof(permissions));
        UserId = userId;
        TenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;
        Permissions = permissions.ToFrozenSet(StringComparer.Ordinal);
        Issuer = string.IsNullOrWhiteSpace(issuer) ? null : issuer;
        Subject = string.IsNullOrWhiteSpace(subject) ? null : subject;
    }

    public string UserId { get; }
    public string? TenantId { get; }
    public IReadOnlySet<string> Permissions { get; }
    public string? Issuer { get; }
    public string? Subject { get; }
}
