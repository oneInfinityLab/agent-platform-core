namespace AgentPlatform.Api.Security;

public interface IApplicationAuthorizer
{
    ValueTask<bool> IsAuthorizedAsync(
        AuthenticatedIdentity? identity,
        string requiredPermission,
        ResourceReference? resource = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Marker for an authorizer reviewed to enforce operation and resource policy.</summary>
public interface ITrustedApplicationAuthorizer : IApplicationAuthorizer
{
}
