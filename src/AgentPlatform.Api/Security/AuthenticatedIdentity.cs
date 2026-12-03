using System.Collections.Frozen;

namespace AgentPlatform.Api.Security;

/// <summary>Identity established inside the trusted server authentication boundary.</summary>
public sealed class AuthenticatedIdentity
{
    internal AuthenticatedIdentity(ValidatedIdentityData validatedIdentity)
    {
        ArgumentNullException.ThrowIfNull(validatedIdentity);
        UserId = validatedIdentity.UserId;
        TenantId = validatedIdentity.TenantId;
        Permissions = validatedIdentity.Permissions.ToFrozenSet(StringComparer.Ordinal);
    }

    public string UserId { get; }
    public string? TenantId { get; }
    public IReadOnlySet<string> Permissions { get; }
}
