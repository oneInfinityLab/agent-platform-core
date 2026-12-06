using Microsoft.EntityFrameworkCore;

namespace AgentPlatform.Api.Persistence;

/// <summary>Idempotently initializes the relational schema and seeds baseline tenant knowledge entries.</summary>
public static class AgentPlatformDatabaseInitializer
{
    public static async Task InitializeAsync(IDbContextFactory<AgentPlatformDbContext> dbFactory, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.EnsureCreatedAsync(cancellationToken);

        if (!await db.KnowledgeDocuments.AnyAsync(cancellationToken))
        {
            var now = DateTimeOffset.UtcNow;
            db.KnowledgeDocuments.AddRange(
                new KnowledgeDocumentEntity
                {
                    TenantId = "local",
                    DocumentId = "platform.core",
                    Name = "Agent Platform Core",
                    Description = "Provider-neutral agent orchestration and security APIs.",
                    Category = "architecture",
                    UpdatedAt = now
                },
                new KnowledgeDocumentEntity
                {
                    TenantId = "local",
                    DocumentId = "platform.genui",
                    Name = "Schema-driven GenUI",
                    Description = "Validated UI contracts rendered from an allowed component registry.",
                    Category = "ui",
                    UpdatedAt = now
                },
                new KnowledgeDocumentEntity
                {
                    TenantId = "local",
                    DocumentId = "platform.mcp",
                    Name = "MCP boundary",
                    Description = "Tool integration boundary for discovery and controlled invocation.",
                    Category = "tools",
                    UpdatedAt = now
                });
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
