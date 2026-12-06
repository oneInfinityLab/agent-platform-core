using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AgentPlatform.Api.Persistence;

public enum PersistenceProviderKind
{
    LocalFile,
    PostgreSQL
}

public sealed class PersistenceSettings
{
    private PersistenceSettings(PersistenceProviderKind kind, string? connectionString, string? localFilePath)
    {
        Kind = kind;
        ConnectionString = connectionString;
        LocalFilePath = localFilePath;
    }

    public PersistenceProviderKind Kind { get; }
    public string? ConnectionString { get; }
    public string? LocalFilePath { get; }

    public static PersistenceSettings Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var provider = configuration["Persistence:Provider"]?.Trim();
        if (string.IsNullOrEmpty(provider) || string.Equals(provider, "LocalFile", StringComparison.OrdinalIgnoreCase))
        {
            var filePath = configuration["Persistence:FilePath"]
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentPlatformCore", "conversations.json");
            return new PersistenceSettings(PersistenceProviderKind.LocalFile, null, filePath);
        }

        if (!string.Equals(provider, "PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsupported Persistence:Provider '{provider}'. Supported values are 'LocalFile' and 'PostgreSQL'.");
        }

        var connectionString = configuration.GetConnectionString("AgentPlatform")?.Trim();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:AgentPlatform is required when Persistence:Provider is PostgreSQL.");
        }

        return new PersistenceSettings(PersistenceProviderKind.PostgreSQL, connectionString, null);
    }
}

public sealed class AgentPlatformDbContext(DbContextOptions<AgentPlatformDbContext> options) : DbContext(options)
{
    public DbSet<ConversationEntity> Conversations => Set<ConversationEntity>();
    public DbSet<ConversationMessageEntity> ConversationMessages => Set<ConversationMessageEntity>();
    public DbSet<ToolExecutionEntity> ToolExecutions => Set<ToolExecutionEntity>();
    public DbSet<ResourceOwnershipEntity> ResourceOwnerships => Set<ResourceOwnershipEntity>();
    public DbSet<McpApprovalEntity> McpApprovals => Set<McpApprovalEntity>();
    public DbSet<InferenceReceiptEntity> InferenceReceipts => Set<InferenceReceiptEntity>();
    public DbSet<KnowledgeDocumentEntity> KnowledgeDocuments => Set<KnowledgeDocumentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConversationEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.OwnerUserId, e.TenantId, e.UpdatedAt });
            entity.HasMany(e => e.Messages).WithOne(m => m.Conversation).HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.ToolExecutions).WithOne(t => t.Conversation).HasForeignKey(t => t.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConversationMessageEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ConversationId, e.CreatedAt });
        });

        modelBuilder.Entity<ToolExecutionEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.OwnerUserId, e.TenantId, e.CreatedAt });
        });

        modelBuilder.Entity<ResourceOwnershipEntity>(entity =>
        {
            entity.HasKey(e => new { e.ResourceType, e.ResourceId });
            entity.HasIndex(e => new { e.OwnerUserId, e.TenantId });
        });

        modelBuilder.Entity<McpApprovalEntity>(entity =>
        {
            entity.HasKey(e => e.ApprovalId);
            entity.HasIndex(e => new { e.TenantId, e.Approved, e.Consumed, e.ExpiresAt });
        });

        modelBuilder.Entity<InferenceReceiptEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.OwnerUserId, e.TenantId, e.CreatedAt });
            entity.HasIndex(e => e.CorrelationId);
        });

        modelBuilder.Entity<KnowledgeDocumentEntity>(entity =>
        {
            entity.HasKey(e => new { e.TenantId, e.DocumentId });
            entity.HasIndex(e => new { e.TenantId, e.Category });
        });
    }
}

public sealed class ConversationEntity
{
    public string Id { get; set; } = string.Empty;
    public string OwnerUserId { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<ConversationMessageEntity> Messages { get; set; } = new();
    public List<ToolExecutionEntity> ToolExecutions { get; set; } = new();
}

public sealed class ConversationMessageEntity
{
    public long Id { get; set; }
    public string ConversationId { get; set; } = string.Empty;
    public ConversationEntity? Conversation { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ToolExecutionEntity
{
    public long Id { get; set; }
    public string? ConversationId { get; set; }
    public ConversationEntity? Conversation { get; set; }
    public string OwnerUserId { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string ToolId { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ResourceOwnershipEntity
{
    public string ResourceType { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string OwnerUserId { get; set; } = string.Empty;
    public string? TenantId { get; set; }
}

public sealed class McpApprovalEntity
{
    public Guid ApprovalId { get; set; }
    public string ToolId { get; set; } = string.Empty;
    public string ArgumentsJson { get; set; } = string.Empty;
    public string RequesterUserId { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string? ConversationId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Approved { get; set; }
    public bool Consumed { get; set; }
    public bool Completed { get; set; }
}

public sealed class InferenceReceiptEntity
{
    public long Id { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string OwnerUserId { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string? ConversationId { get; set; }
    public string ModelProvider { get; set; } = string.Empty;
    public string PinnedModelId { get; set; } = string.Empty;
    public string ResolvedModelVersion { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public long LatencyMs { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class KnowledgeDocumentEntity
{
    public string TenantId { get; set; } = string.Empty;
    public string DocumentId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "platform";
    public DateTimeOffset UpdatedAt { get; set; }
}
