using AgentPlatform.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace AgentPlatform.Api.Persistence;

public sealed class EfConversationStore(IDbContextFactory<AgentPlatformDbContext> dbFactory) : IConversationStore
{
    public async Task<ConversationRecord> CreateAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var entity = new ConversationEntity
        {
            Id = Guid.NewGuid().ToString("N"),
            OwnerUserId = ownerUserId,
            TenantId = tenantId,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Conversations.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ToRecord(entity);
    }

    public async Task<ConversationRecord> AppendTurnAsync(string ownerUserId, string? tenantId, string? conversationId, string userMessage, string assistantMessage, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        ConversationEntity entity;
        if (conversationId is null)
        {
            entity = new ConversationEntity
            {
                Id = Guid.NewGuid().ToString("N"),
                OwnerUserId = ownerUserId,
                TenantId = tenantId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Conversations.Add(entity);
        }
        else
        {
            entity = await db.Conversations
                .Include(c => c.Messages)
                .Include(c => c.ToolExecutions)
                .SingleOrDefaultAsync(c => c.Id == conversationId && c.OwnerUserId == ownerUserId && c.TenantId == tenantId, cancellationToken)
                ?? throw new KeyNotFoundException("Conversation not found.");
            entity.UpdatedAt = now;
        }

        entity.Messages.Add(new ConversationMessageEntity { ConversationId = entity.Id, Role = "user", Content = userMessage, CreatedAt = now });
        entity.Messages.Add(new ConversationMessageEntity { ConversationId = entity.Id, Role = "assistant", Content = assistantMessage, CreatedAt = now });
        await db.SaveChangesAsync(cancellationToken);
        return ToRecord(entity);
    }

    public async Task<IReadOnlyList<ConversationRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = await db.Conversations
            .AsNoTracking()
            .Include(c => c.Messages)
            .Include(c => c.ToolExecutions)
            .Where(c => c.OwnerUserId == ownerUserId && c.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        return items.OrderByDescending(c => c.UpdatedAt).Select(ToRecord).ToArray();
    }

    public async Task<ConversationRecord?> GetAsync(string ownerUserId, string? tenantId, string conversationId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Conversations
            .AsNoTracking()
            .Include(c => c.Messages)
            .Include(c => c.ToolExecutions)
            .SingleOrDefaultAsync(c => c.Id == conversationId && c.OwnerUserId == ownerUserId && c.TenantId == tenantId, cancellationToken);
        return entity is null ? null : ToRecord(entity);
    }

    public async Task RecordToolExecutionAsync(string ownerUserId, string? tenantId, string? conversationId, string toolId, string outcome, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (conversationId is not null)
        {
            var conversation = await db.Conversations
                .SingleOrDefaultAsync(c => c.Id == conversationId && c.OwnerUserId == ownerUserId && c.TenantId == tenantId, cancellationToken)
                ?? throw new KeyNotFoundException("Conversation not found.");
            conversation.UpdatedAt = now;
        }

        db.ToolExecutions.Add(new ToolExecutionEntity
        {
            ConversationId = conversationId,
            OwnerUserId = ownerUserId,
            TenantId = tenantId,
            ToolId = toolId,
            Outcome = outcome,
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ConversationRecord ToRecord(ConversationEntity entity) =>
        new(
            entity.Id,
            entity.OwnerUserId,
            entity.TenantId,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.Messages.OrderBy(m => m.Id).Select(m => new ConversationMessage(m.Role, m.Content, m.CreatedAt)).ToArray(),
            entity.ToolExecutions.OrderBy(t => t.Id).Select(t => new ToolExecutionRecord(t.ToolId, t.Outcome, t.CreatedAt)).ToArray());
}

public sealed class EfResourceOwnershipLookup(IDbContextFactory<AgentPlatformDbContext> dbFactory) : IResourceOwnershipLookup
{
    public async ValueTask<ResourceOwnership?> FindOwnershipAsync(ResourceReference resource, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ResourceOwnerships
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.ResourceType == resource.ResourceType && r.ResourceId == resource.ResourceId, cancellationToken);
        return entity is null ? null : new ResourceOwnership(entity.ResourceType, entity.ResourceId, entity.OwnerUserId, entity.TenantId);
    }
}

public sealed class EfApprovalStore(IDbContextFactory<AgentPlatformDbContext> dbFactory) : IApprovalStore
{
    public async Task CreateAsync(ApprovalRecord record, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.McpApprovals.Add(new McpApprovalEntity
        {
            ApprovalId = record.ApprovalId,
            ToolId = record.ToolId,
            ArgumentsJson = record.ArgumentsJson,
            RequesterUserId = record.RequesterUserId,
            TenantId = record.TenantId,
            ConversationId = record.ConversationId,
            ExpiresAt = record.ExpiresAt,
            Approved = record.Approved,
            Consumed = record.Consumed,
            Completed = record.Completed
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalRecord>> ListPendingForTenantAsync(string? tenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = await db.McpApprovals
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.Approved && !a.Consumed)
            .ToListAsync(cancellationToken);
        return items.Where(a => a.ExpiresAt > now).Select(ToRecord).ToArray();
    }

    public async Task<ApprovalRecord?> GetAsync(Guid approvalId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.McpApprovals.AsNoTracking().SingleOrDefaultAsync(a => a.ApprovalId == approvalId, cancellationToken);
        return entity is null ? null : ToRecord(entity);
    }

    public async Task<ApprovalMutationOutcome> TryApproveAsync(Guid approvalId, string approverUserId, string? approverTenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.McpApprovals.AsNoTracking().SingleOrDefaultAsync(a => a.ApprovalId == approvalId, cancellationToken);
        if (existing is null ||
            existing.ExpiresAt <= now ||
            string.Equals(existing.RequesterUserId, approverUserId, StringComparison.Ordinal) ||
            !string.Equals(existing.TenantId, approverTenantId, StringComparison.Ordinal))
        {
            return ApprovalMutationOutcome.Forbidden;
        }

        if (existing.Approved || existing.Consumed)
        {
            return ApprovalMutationOutcome.Conflict;
        }

        var updated = await db.McpApprovals
            .Where(a => a.ApprovalId == approvalId && !a.Approved && !a.Consumed)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Approved, true), cancellationToken);
        return updated == 1 ? ApprovalMutationOutcome.Succeeded : ApprovalMutationOutcome.Conflict;
    }

    public async Task<(ApprovalMutationOutcome Outcome, ApprovalRecord? Record)> TryConsumeForExecutionAsync(Guid approvalId, string requesterUserId, string? requesterTenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.McpApprovals.AsNoTracking().SingleOrDefaultAsync(a => a.ApprovalId == approvalId, cancellationToken);
        if (existing is null)
        {
            return (ApprovalMutationOutcome.NotFound, null);
        }

        if (!string.Equals(existing.RequesterUserId, requesterUserId, StringComparison.Ordinal) ||
            !string.Equals(existing.TenantId, requesterTenantId, StringComparison.Ordinal))
        {
            return (ApprovalMutationOutcome.Forbidden, null);
        }

        if (existing.ExpiresAt <= now || !existing.Approved || existing.Consumed)
        {
            return (ApprovalMutationOutcome.Conflict, null);
        }

        var updated = await db.McpApprovals
            .Where(a => a.ApprovalId == approvalId && a.Approved && !a.Consumed)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Consumed, true), cancellationToken);
        if (updated != 1)
        {
            return (ApprovalMutationOutcome.Conflict, null);
        }

        return (ApprovalMutationOutcome.Succeeded, ToRecord(existing) with { Consumed = true });
    }

    public async Task MarkCompletedAsync(Guid approvalId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.McpApprovals
            .Where(a => a.ApprovalId == approvalId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Completed, true), cancellationToken);
    }

    private static ApprovalRecord ToRecord(McpApprovalEntity e) =>
        new(e.ApprovalId, e.ToolId, e.ArgumentsJson, e.RequesterUserId, e.TenantId, e.ConversationId, e.ExpiresAt, e.Approved, e.Consumed, e.Completed);
}

public sealed class EfInferenceReceiptStore(IDbContextFactory<AgentPlatformDbContext> dbFactory) : IInferenceReceiptStore
{
    public async Task RecordAsync(InferenceReceiptRecord receipt, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.InferenceReceipts.Add(new InferenceReceiptEntity
        {
            CorrelationId = receipt.CorrelationId,
            OwnerUserId = receipt.OwnerUserId,
            TenantId = receipt.TenantId,
            ConversationId = receipt.ConversationId,
            ModelProvider = receipt.ModelProvider,
            PinnedModelId = receipt.PinnedModelId,
            ResolvedModelVersion = receipt.ResolvedModelVersion,
            PromptVersion = receipt.PromptVersion,
            PromptTokens = receipt.PromptTokens,
            CompletionTokens = receipt.CompletionTokens,
            LatencyMs = receipt.LatencyMs,
            CreatedAt = receipt.CreatedAt
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InferenceReceiptRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = await db.InferenceReceipts
            .AsNoTracking()
            .Where(r => r.OwnerUserId == ownerUserId && r.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        return items
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new InferenceReceiptRecord(
                r.CorrelationId,
                r.OwnerUserId,
                r.TenantId,
                r.ConversationId,
                r.ModelProvider,
                r.PinnedModelId,
                r.ResolvedModelVersion,
                r.PromptVersion,
                r.PromptTokens,
                r.CompletionTokens,
                r.LatencyMs,
                r.CreatedAt))
            .ToArray();
    }
}

public sealed class EfKnowledgeSearchStore(IDbContextFactory<AgentPlatformDbContext> dbFactory) : IKnowledgeSearchStore
{
    public async Task<IReadOnlyList<KnowledgeDocumentItem>> SearchAsync(string? tenantId, string query, int maxResults = 20, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<KnowledgeDocumentItem>();
        }

        var normalizedTenant = tenantId.Trim();
        var term = query.Trim().ToLowerInvariant();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Tenant filter is enforced unconditionally at the SQL data layer, never via prompts or caller payloads.
        var docs = await db.KnowledgeDocuments
            .AsNoTracking()
            .Where(d => d.TenantId == normalizedTenant &&
                        (d.Name.ToLower().Contains(term) ||
                         d.Description.ToLower().Contains(term) ||
                         d.Category.ToLower().Contains(term)))
            .Take(Math.Clamp(maxResults, 1, 50))
            .ToListAsync(cancellationToken);

        return docs.Select(d => new KnowledgeDocumentItem(d.DocumentId, d.Name, d.Description, d.Category)).ToArray();
    }

    public async Task UpsertAsync(string tenantId, string id, string name, string description, string category = "platform", CancellationToken cancellationToken = default)
    {
        var normalizedTenant = tenantId.Trim();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.KnowledgeDocuments
            .SingleOrDefaultAsync(d => d.TenantId == normalizedTenant && d.DocumentId == id, cancellationToken);
        if (existing is null)
        {
            db.KnowledgeDocuments.Add(new KnowledgeDocumentEntity
            {
                TenantId = normalizedTenant,
                DocumentId = id,
                Name = name,
                Description = description,
                Category = category,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.Name = name;
            existing.Description = description;
            existing.Category = category;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
