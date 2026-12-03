namespace AgentPlatform.Api.Security;

public interface IResourceOwnershipLookup
{
    ValueTask<ResourceOwnership?> FindOwnershipAsync(ResourceReference resource, CancellationToken cancellationToken = default);
}
