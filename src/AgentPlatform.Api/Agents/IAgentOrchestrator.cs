using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Agents;

public interface IAgentOrchestrator
{
    Task<AgentResponse> RespondAsync(
        AgentRequest request,
        AuthenticatedIdentity? identity,
        CancellationToken cancellationToken);
}
