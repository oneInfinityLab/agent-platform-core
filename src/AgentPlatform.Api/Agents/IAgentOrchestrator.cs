namespace AgentPlatform.Api.Agents;

public interface IAgentOrchestrator
{
    Task<AgentResponse> RespondAsync(
        AgentRequest request,
        CancellationToken cancellationToken);
}
