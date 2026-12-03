using AgentPlatform.Api.Models;

namespace AgentPlatform.Api.Agents;

public sealed class AgentOrchestrator(IModelProvider modelProvider) : IAgentOrchestrator
{
    public async Task<AgentResponse> RespondAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        var message = await modelProvider.GenerateAsync(request.Message, cancellationToken);

        return new AgentResponse(
            message,
            modelProvider.Name,
            DateTimeOffset.UtcNow);
    }
}
