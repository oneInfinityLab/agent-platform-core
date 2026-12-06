namespace AgentPlatform.Api.Persistence;

public sealed class InMemoryInferenceReceiptStore : IInferenceReceiptStore
{
    private const int MaxReceipts = 5_000;
    private readonly object sync = new();
    private readonly List<InferenceReceiptRecord> receipts = new();

    public Task RecordAsync(InferenceReceiptRecord receipt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            receipts.Add(receipt);
            if (receipts.Count > MaxReceipts)
            {
                receipts.RemoveRange(0, receipts.Count - MaxReceipts);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<InferenceReceiptRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            IReadOnlyList<InferenceReceiptRecord> result = receipts
                .Where(r => string.Equals(r.OwnerUserId, ownerUserId, StringComparison.Ordinal) &&
                            string.Equals(r.TenantId, tenantId, StringComparison.Ordinal))
                .OrderByDescending(r => r.CreatedAt)
                .ToArray();
            return Task.FromResult(result);
        }
    }
}

public sealed class InMemoryKnowledgeSearchStore : IKnowledgeSearchStore
{
    private static readonly KnowledgeDocumentItem[] DefaultSeed =
    [
        new("platform.core", "Agent Platform Core", "Provider-neutral agent orchestration and security APIs.", "architecture"),
        new("platform.genui", "Schema-driven GenUI", "Validated UI contracts rendered from an allowed component registry.", "ui"),
        new("platform.mcp", "MCP boundary", "Tool integration boundary for discovery and controlled invocation.", "tools")
    ];

    private readonly object sync = new();
    private readonly Dictionary<string, List<KnowledgeDocumentItem>> tenantDocuments = new(StringComparer.Ordinal);

    public Task<IReadOnlyList<KnowledgeDocumentItem>> SearchAsync(string? tenantId, string query, int maxResults = 20, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(query))
        {
            return Task.FromResult<IReadOnlyList<KnowledgeDocumentItem>>(Array.Empty<KnowledgeDocumentItem>());
        }

        var key = NormalizeTenant(tenantId);
        lock (sync)
        {
            var source = tenantDocuments.TryGetValue(key, out var custom)
                ? custom
                : (IReadOnlyList<KnowledgeDocumentItem>)DefaultSeed;
            IReadOnlyList<KnowledgeDocumentItem> matches = source
                .Where(item =>
                    item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(Math.Clamp(maxResults, 1, 50))
                .ToArray();
            return Task.FromResult(matches);
        }
    }

    public Task UpsertAsync(string tenantId, string id, string name, string description, string category = "platform", CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = NormalizeTenant(tenantId);
        lock (sync)
        {
            if (!tenantDocuments.TryGetValue(key, out var docs))
            {
                docs = new List<KnowledgeDocumentItem>(DefaultSeed);
                tenantDocuments[key] = docs;
            }

            var index = docs.FindIndex(d => string.Equals(d.Id, id, StringComparison.Ordinal));
            var item = new KnowledgeDocumentItem(id, name, description, category);
            if (index >= 0) docs[index] = item;
            else docs.Add(item);
        }

        return Task.CompletedTask;
    }

    private static string NormalizeTenant(string? tenantId) =>
        string.IsNullOrWhiteSpace(tenantId) ? "default" : tenantId.Trim();
}

public sealed class InMemoryApprovalStore : IApprovalStore
{
    private const int MaxPendingApprovals = 1024;
    private readonly object sync = new();
    private readonly Dictionary<Guid, ApprovalRecord> approvals = new();

    public Task CreateAsync(ApprovalRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var expiredId in approvals.Where(pair => pair.Value.ExpiresAt <= now || pair.Value.Consumed).Select(pair => pair.Key).ToArray())
            {
                approvals.Remove(expiredId);
            }

            if (approvals.Count >= MaxPendingApprovals)
            {
                throw new InvalidOperationException("The pending approval limit was reached.");
            }

            approvals[record.ApprovalId] = record;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ApprovalRecord>> ListPendingForTenantAsync(string? tenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            IReadOnlyList<ApprovalRecord> pending = approvals.Values
                .Where(item =>
                    string.Equals(item.TenantId, tenantId, StringComparison.Ordinal) &&
                    !item.Consumed &&
                    !item.Approved &&
                    item.ExpiresAt > now)
                .ToArray();
            return Task.FromResult(pending);
        }
    }

    public Task<ApprovalRecord?> GetAsync(Guid approvalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            return Task.FromResult(approvals.TryGetValue(approvalId, out var record) ? record : null);
        }
    }

    public Task<ApprovalMutationOutcome> TryApproveAsync(Guid approvalId, string approverUserId, string? approverTenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!approvals.TryGetValue(approvalId, out var record) ||
                record.ExpiresAt <= now ||
                string.Equals(record.RequesterUserId, approverUserId, StringComparison.Ordinal) ||
                !string.Equals(record.TenantId, approverTenantId, StringComparison.Ordinal))
            {
                return Task.FromResult(ApprovalMutationOutcome.Forbidden);
            }

            if (record.Approved || record.Consumed)
            {
                return Task.FromResult(ApprovalMutationOutcome.Conflict);
            }

            approvals[approvalId] = record with { Approved = true };
            return Task.FromResult(ApprovalMutationOutcome.Succeeded);
        }
    }

    public Task<(ApprovalMutationOutcome Outcome, ApprovalRecord? Record)> TryConsumeForExecutionAsync(Guid approvalId, string requesterUserId, string? requesterTenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!approvals.TryGetValue(approvalId, out var record))
            {
                return Task.FromResult<(ApprovalMutationOutcome, ApprovalRecord?)>((ApprovalMutationOutcome.NotFound, null));
            }

            if (!string.Equals(record.RequesterUserId, requesterUserId, StringComparison.Ordinal) ||
                !string.Equals(record.TenantId, requesterTenantId, StringComparison.Ordinal))
            {
                return Task.FromResult<(ApprovalMutationOutcome, ApprovalRecord?)>((ApprovalMutationOutcome.Forbidden, null));
            }

            if (record.ExpiresAt <= now || !record.Approved || record.Consumed)
            {
                return Task.FromResult<(ApprovalMutationOutcome, ApprovalRecord?)>((ApprovalMutationOutcome.Conflict, null));
            }

            var consumed = record with { Consumed = true };
            approvals[approvalId] = consumed;
            return Task.FromResult<(ApprovalMutationOutcome, ApprovalRecord?)>((ApprovalMutationOutcome.Succeeded, consumed));
        }
    }

    public Task MarkCompletedAsync(Guid approvalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (approvals.TryGetValue(approvalId, out var record))
            {
                approvals[approvalId] = record with { Completed = true };
            }
        }

        return Task.CompletedTask;
    }
}
