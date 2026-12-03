namespace AgentPlatform.Api.Security;

public sealed class DenyByDefaultApplicationAuthorizer : IApplicationAuthorizer
{
    public ValueTask<bool> IsAuthorizedAsync(
        AuthenticatedIdentity? identity,
        string requiredPermission,
        ResourceScope? resource = null,
        CancellationToken cancellationToken = default)
    {
        if (identity is null || string.IsNullOrWhiteSpace(requiredPermission) ||
            !identity.Permissions.Contains(requiredPermission)) return ValueTask.FromResult(false);
        if (resource is not null &&
            (!string.Equals(identity.UserId, resource.OwnerUserId, StringComparison.Ordinal) ||
             !string.Equals(identity.TenantId, resource.TenantId, StringComparison.Ordinal))) return ValueTask.FromResult(false);
        return ValueTask.FromResult(true);
    }
}
