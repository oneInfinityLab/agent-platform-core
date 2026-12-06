namespace AgentPlatform.Api.Persistence;

public sealed record InferenceReceiptRecord(
    string CorrelationId,
    string OwnerUserId,
    string? TenantId,
    string? ConversationId,
    string ModelProvider,
    string PinnedModelId,
    string ResolvedModelVersion,
    string PromptVersion,
    int PromptTokens,
    int CompletionTokens,
    long LatencyMs,
    DateTimeOffset CreatedAt);

public interface IInferenceReceiptStore
{
    Task RecordAsync(InferenceReceiptRecord receipt, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InferenceReceiptRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default);
}

public sealed record KnowledgeDocumentItem(string Id, string Name, string Description, string Category = "platform");

public interface IKnowledgeSearchStore
{
    Task<IReadOnlyList<KnowledgeDocumentItem>> SearchAsync(string? tenantId, string query, int maxResults = 20, CancellationToken cancellationToken = default);
    Task UpsertAsync(string tenantId, string id, string name, string description, string category = "platform", CancellationToken cancellationToken = default);
}

public sealed record ApprovalRecord(
    Guid ApprovalId,
    string ToolId,
    string ArgumentsJson,
    string RequesterUserId,
    string? TenantId,
    string? ConversationId,
    DateTimeOffset ExpiresAt,
    bool Approved,
    bool Consumed,
    bool Completed);

public enum ApprovalMutationOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    Conflict
}

public interface IApprovalStore
{
    Task CreateAsync(ApprovalRecord record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApprovalRecord>> ListPendingForTenantAsync(string? tenantId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<ApprovalRecord?> GetAsync(Guid approvalId, CancellationToken cancellationToken = default);
    Task<ApprovalMutationOutcome> TryApproveAsync(Guid approvalId, string approverUserId, string? approverTenantId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<(ApprovalMutationOutcome Outcome, ApprovalRecord? Record)> TryConsumeForExecutionAsync(Guid approvalId, string requesterUserId, string? requesterTenantId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task MarkCompletedAsync(Guid approvalId, CancellationToken cancellationToken = default);
}
