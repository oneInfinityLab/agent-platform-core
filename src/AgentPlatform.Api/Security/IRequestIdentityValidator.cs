namespace AgentPlatform.Api.Security;

/// <summary>Validates credentials and returns identity data trusted by the server.</summary>
public interface IRequestIdentityValidator
{
    ValueTask<AuthenticatedIdentity?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken);
}

/// <summary>Safe default until a real trusted identity adapter is configured.</summary>
public sealed class RejectAllRequestIdentityValidator : IRequestIdentityValidator
{
    public ValueTask<AuthenticatedIdentity?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken) =>
        ValueTask.FromResult<AuthenticatedIdentity?>(null);
}
