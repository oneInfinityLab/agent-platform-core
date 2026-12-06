using AgentPlatform.Api.Models;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Agents;

public sealed class AgentOrchestrator(
    IModelProvider modelProvider,
    IApplicationAuthorizer authorizer,
    IPromptRegistry? promptRegistry = null,
    IConversationStore? conversationStore = null,
    ITenantUsageGuard? usageGuard = null) : IAgentOrchestrator
{
    public const int MaxHistoryTurns = 10;
    public const int MaxHistoryCharacters = 8_000;

    private readonly IPromptRegistry prompts = promptRegistry ?? new PromptRegistry();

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

        var tenantKey = string.IsNullOrWhiteSpace(identity?.TenantId)
            ? identity?.UserId ?? "unknown"
            : identity!.TenantId!;

        if (usageGuard is not null)
        {
            var decision = usageGuard.TryAcquireRequest(tenantKey);
            if (!decision.Allowed)
            {
                throw new TenantRateLimitExceededException(decision.Reason ?? "Tenant usage limit exceeded.");
            }
        }

        var history = await LoadBoundedHistoryAsync(request.ConversationId, identity, cancellationToken);
        var activePrompt = prompts.GetActivePrompt();

        var completion = await modelProvider.GenerateAsync(
            new ModelCompletionRequest(
                SystemPrompt: activePrompt.Template,
                PromptVersion: activePrompt.Version,
                History: history,
                UserMessage: request.Message),
            cancellationToken);

        usageGuard?.RecordUsage(tenantKey, completion.PromptTokens, completion.CompletionTokens);

        return new AgentResponse(
            Message: completion.Content,
            ModelProvider: completion.ProviderName,
            CreatedAt: DateTimeOffset.UtcNow,
            ConversationId: request.ConversationId,
            ModelVersion: completion.ResolvedModelVersion,
            PromptVersion: activePrompt.Version,
            PromptTokens: completion.PromptTokens,
            CompletionTokens: completion.CompletionTokens,
            LatencyMs: completion.LatencyMs);
    }

    private async Task<IReadOnlyList<ModelChatTurn>> LoadBoundedHistoryAsync(
        string? conversationId,
        AuthenticatedIdentity? identity,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(conversationId) || identity is null || conversationStore is null)
        {
            return Array.Empty<ModelChatTurn>();
        }

        var existing = await conversationStore.GetAsync(identity.UserId, identity.TenantId, conversationId, cancellationToken);
        if (existing is null || existing.Messages.Count == 0)
        {
            return Array.Empty<ModelChatTurn>();
        }

        var selected = new List<ModelChatTurn>();
        var totalChars = 0;

        for (var index = existing.Messages.Count - 1; index >= 0 && selected.Count < MaxHistoryTurns; index--)
        {
            var msg = existing.Messages[index];
            if (string.IsNullOrWhiteSpace(msg.Content)) continue;
            if (totalChars + msg.Content.Length > MaxHistoryCharacters && selected.Count > 0)
            {
                break;
            }

            selected.Add(new ModelChatTurn(msg.Role, msg.Content));
            totalChars += msg.Content.Length;
        }

        selected.Reverse();
        return selected;
    }
}
