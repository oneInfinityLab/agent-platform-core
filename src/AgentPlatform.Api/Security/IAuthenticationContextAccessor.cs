namespace AgentPlatform.Api.Security;

public interface IAuthenticationContextAccessor
{
    AuthenticatedIdentity? Identity { get; }
}
