namespace AgentPlatform.Api.Security;

/// <summary>Returns claims only when the supplied bearer credential passes the configured validation policy.</summary>
public interface IRequestIdentityValidator
{
    ValueTask<ValidatedIdentityData?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken);
}

/// <summary>Marker for a validator that authenticates credentials. The reject-all fallback must not implement this.</summary>
public interface ITrustedRequestIdentityValidator : IRequestIdentityValidator
{
}

/// <summary>Safe default until a trusted authentication adapter is configured.</summary>
public sealed class RejectAllRequestIdentityValidator : IRequestIdentityValidator
{
    public ValueTask<ValidatedIdentityData?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ValidatedIdentityData?>(null);
}
