namespace AgentPlatform.Api.Security;

public sealed class AuthenticationContext : IAuthenticationContextAccessor
{
    public AuthenticatedIdentity? Identity { get; private set; }

    // Only authentication middleware may turn validator-approved claims into application identity.
    internal void Establish(ValidatedIdentityData validatedIdentity) => Identity = new AuthenticatedIdentity(validatedIdentity);
}
