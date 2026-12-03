namespace AgentPlatform.Api.Security;

public sealed class AuthenticationContext : IAuthenticationContextAccessor
{
    public AuthenticatedIdentity? Identity { get; private set; }
    internal void Establish(AuthenticatedIdentity identity) => Identity = identity;
}
