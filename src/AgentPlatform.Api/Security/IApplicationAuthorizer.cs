namespace AgentPlatform.Api.Security;

public interface IApplicationAuthorizer
{
    ValueTask<bool> IsAuthorizedAsync(
        AuthenticatedIdentity? identity,
        string requiredPermission,
        ResourceScope? resource = null,
        CancellationToken cancellationToken = default);
}
