using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Agents;

public sealed class AgentOrchestrator(IModelProvider modelProvider, IApplicationAuthorizer authorizer) : IAgentOrchestrator
{
    public async Task<AgentResponse> RespondAsync(
        AgentRequest request,
        AuthenticatedIdentity? identity,
        CancellationToken cancellationToken)
    {
        ResourceReference? resource = string.IsNullOrWhiteSpace(request.ResourceId)
            ? null
            : new ResourceReference("agent-context", request.ResourceId);

        if (!await authorizer.IsAuthorizedAsync(identity, "agent:respond", resource, cancellationToken))
        {
            throw new UnauthorizedAccessException("The identity is not authorized to perform this operation.");
        }

        var message = await modelProvider.GenerateAsync(request.Message, cancellationToken);
        return new AgentResponse(message, modelProvider.Name, DateTimeOffset.UtcNow);
    }
}
