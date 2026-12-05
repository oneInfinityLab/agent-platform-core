namespace AgentPlatform.Api.Persistence;

public interface IConversationStore
{
    Task<ConversationRecord> AppendTurnAsync(string ownerUserId, string? tenantId, string? conversationId, string userMessage, string assistantMessage, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ConversationRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default);
    Task<ConversationRecord?> GetAsync(string ownerUserId, string? tenantId, string conversationId, CancellationToken cancellationToken = default);
    Task<ConversationRecord> CreateAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default);
    Task RecordToolExecutionAsync(string ownerUserId, string? tenantId, string? conversationId, string toolId, string outcome, CancellationToken cancellationToken = default);
}
