namespace AgentPlatform.Api.Security;

public sealed class DenyByDefaultApplicationAuthorizer(IResourceOwnershipLookup ownershipLookup) : ITrustedApplicationAuthorizer
{
    public async ValueTask<bool> IsAuthorizedAsync(
        AuthenticatedIdentity? identity,
        string requiredPermission,
        ResourceReference? resource = null,
        CancellationToken cancellationToken = default)
    {
        if (identity is null) return false;

        ResourceOwnership? ownership = null;
        if (resource is not null)
        {
            ownership = await ownershipLookup.FindOwnershipAsync(resource, cancellationToken);
            if (ownership is null ||
                !string.Equals(ownership.ResourceType, resource.ResourceType, StringComparison.Ordinal) ||
                !string.Equals(ownership.ResourceId, resource.ResourceId, StringComparison.Ordinal)) return false;
        }

        if (string.IsNullOrWhiteSpace(requiredPermission) || !identity.Permissions.Contains(requiredPermission)) return false;
        return ownership is null ||
               (string.Equals(identity.UserId, ownership.OwnerUserId, StringComparison.Ordinal) &&
                string.Equals(identity.TenantId, ownership.TenantId, StringComparison.Ordinal));
    }
}
