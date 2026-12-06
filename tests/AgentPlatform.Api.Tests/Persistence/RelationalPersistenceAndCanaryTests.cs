using System.Text.Json;
using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Tools;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AgentPlatform.Api.Tests.Persistence;

public sealed class RelationalPersistenceAndCanaryTests : IAsyncDisposable
{
    private readonly SqliteConnection connection;
    private readonly DbContextOptions<AgentPlatformDbContext> options;
    private readonly TestDbContextFactory dbFactory;

    public RelationalPersistenceAndCanaryTests()
    {
        connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        options = new DbContextOptionsBuilder<AgentPlatformDbContext>()
            .UseSqlite(connection)
            .Options;
        dbFactory = new TestDbContextFactory(options);
        using var db = new AgentPlatformDbContext(options);
        db.Database.EnsureCreated();
    }

    public async ValueTask DisposeAsync() => await connection.DisposeAsync();

    [Fact]
    public void PersistenceSettings_DefaultsToLocalFileAndFailsClosedForIncompletePostgreSql()
    {
        var defaultSettings = PersistenceSettings.Read(new ConfigurationBuilder().Build());
        Assert.Equal(PersistenceProviderKind.LocalFile, defaultSettings.Kind);

        var missingConn = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Persistence:Provider"] = "PostgreSQL" })
            .Build();
        Assert.Throws<InvalidOperationException>(() => PersistenceSettings.Read(missingConn));

        var validPg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSQL",
                ["ConnectionStrings:AgentPlatform"] = "Host=127.0.0.1;Port=5432;Database=agent_platform;Username=agent_platform;Password=test"
            })
            .Build();
        Assert.Equal(PersistenceProviderKind.PostgreSQL, PersistenceSettings.Read(validPg).Kind);
    }

    [Fact]
    public async Task EfConversationStore_PersistsTurnsAndIsolatesOwnersAndTenants()
    {
        var store = new EfConversationStore(dbFactory);
        var created = await store.AppendTurnAsync("user-a", "tenant-a", null, "hello", "world");
        await store.RecordToolExecutionAsync("user-a", "tenant-a", created.Id, "catalog.search", "succeeded");

        // Fresh store instance simulating an API restart against the same relational DB.
        var reloadedStore = new EfConversationStore(dbFactory);
        var reloaded = await reloadedStore.GetAsync("user-a", "tenant-a", created.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(2, reloaded!.Messages.Count);
        Assert.Single(reloaded.ToolExecutions!);

        // Cross-user and cross-tenant reads must return null.
        Assert.Null(await reloadedStore.GetAsync("user-b", "tenant-a", created.Id));
        Assert.Null(await reloadedStore.GetAsync("user-a", "tenant-b", created.Id));
    }

    [Fact]
    public async Task EfApprovalStore_EnforcesDistinctAdminAtomicSingleUseAndSurvivesRestart()
    {
        var registry = ToolRegistryFactory.CreateLocalReadOnlyRegistry();
        var authorizer = new DenyByDefaultApplicationAuthorizer(new InMemoryResourceOwnershipLookup());
        var knowledge = new EfKnowledgeSearchStore(dbFactory);
        await knowledge.UpsertAsync("tenant-a", "doc-1", "CLM Architecture", "Enterprise contract lifecycle overview", "advisory");

        var executor = new ReadOnlyToolExecutor(registry, authorizer, new EfConversationStore(dbFactory), knowledge);
        var workflow = new McpApprovalWorkflow(registry, authorizer, executor, new EfApprovalStore(dbFactory));

        var requester = new AuthenticatedIdentity(new ValidatedIdentityData("user-a", new[] { "agent:respond" }, "tenant-a"));
        var sameTenantAdmin = new AuthenticatedIdentity(new ValidatedIdentityData("admin-a", new[] { "agent:admin" }, "tenant-a"));
        var otherTenantAdmin = new AuthenticatedIdentity(new ValidatedIdentityData("admin-b", new[] { "agent:admin" }, "tenant-b"));

        using var args = JsonDocument.Parse("""{"query":"CLM"}""");
        var approvalId = await workflow.RequestAsync("catalog.search", args.RootElement, requester, CancellationToken.None);

        // Self-approval and cross-tenant approval must fail.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => workflow.ApproveAsync(approvalId, requester, CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => workflow.ApproveAsync(approvalId, otherTenantAdmin, CancellationToken.None));

        // Same-tenant separate admin approves.
        await workflow.ApproveAsync(approvalId, sameTenantAdmin, CancellationToken.None);

        // Fresh workflow instance simulating API restart executes once, then rejects replay.
        var restartedWorkflow = new McpApprovalWorkflow(registry, authorizer, executor, new EfApprovalStore(dbFactory));
        var output = await restartedWorkflow.ExecuteApprovedAsync(approvalId, requester, CancellationToken.None);
        Assert.Contains("CLM Architecture", output.GetRawText(), StringComparison.Ordinal);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            restartedWorkflow.ExecuteApprovedAsync(approvalId, requester, CancellationToken.None));
    }

    [Fact]
    public async Task EfInferenceReceiptStore_PersistsReceiptsAndIsolatesTenants()
    {
        var store = new EfInferenceReceiptStore(dbFactory);
        await store.RecordAsync(new InferenceReceiptRecord(
            CorrelationId: "AP-1234567890ABCDEF",
            OwnerUserId: "user-a",
            TenantId: "tenant-a",
            ConversationId: "conv-1",
            ModelProvider: "openai",
            PinnedModelId: "gpt-4o-mini-2024-07-18",
            ResolvedModelVersion: "gpt-4o-mini-2024-07-18",
            PromptVersion: "v1",
            PromptTokens: 120,
            CompletionTokens: 45,
            LatencyMs: 92,
            CreatedAt: DateTimeOffset.UtcNow));

        var tenantAReceipts = await store.ListAsync("user-a", "tenant-a");
        Assert.Single(tenantAReceipts);
        Assert.Equal("AP-1234567890ABCDEF", tenantAReceipts[0].CorrelationId);

        Assert.Empty(await store.ListAsync("user-a", "tenant-b"));
        Assert.Empty(await store.ListAsync("user-b", "tenant-a"));
    }

    [Fact]
    public async Task CrossTenantCanary_TenantBSearchNeverReturnsTenantACanaryDocument()
    {
        const string canaryToken = "CANARY-TENANT-A-9F3C2B";
        var knowledge = new EfKnowledgeSearchStore(dbFactory);
        await knowledge.UpsertAsync("tenant-a", "secret-contract-a", "Confidential RFP A", $"Customer A terms {canaryToken}", "rfp");
        await knowledge.UpsertAsync("tenant-b", "public-doc-b", "Tenant B Playbook", "Standard onboarding architecture", "advisory");

        var registry = ToolRegistryFactory.CreateLocalReadOnlyRegistry();
        var authorizer = new DenyByDefaultApplicationAuthorizer(new InMemoryResourceOwnershipLookup());
        var executor = new ReadOnlyToolExecutor(registry, authorizer, knowledgeStore: knowledge);

        var tenantAUser = new AuthenticatedIdentity(new ValidatedIdentityData("user-a", new[] { "agent:respond" }, "tenant-a"));
        var tenantBUser = new AuthenticatedIdentity(new ValidatedIdentityData("user-b", new[] { "agent:respond" }, "tenant-b"));

        using var canaryQuery = JsonDocument.Parse($$"""{"query":"{{canaryToken}}"}""");

        var tenantBResult = await executor.ExecuteAsync("catalog.search", canaryQuery.RootElement, tenantBUser, CancellationToken.None);
        Assert.DoesNotContain(canaryToken, tenantBResult.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(0, tenantBResult.GetProperty("items").GetArrayLength());

        var tenantAResult = await executor.ExecuteAsync("catalog.search", canaryQuery.RootElement, tenantAUser, CancellationToken.None);
        Assert.Contains(canaryToken, tenantAResult.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(1, tenantAResult.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task GoldenQuestionEval_PromptVersionsProduceValidTraceableReceipts(string promptVersion)
    {
        var identity = new AuthenticatedIdentity(new ValidatedIdentityData("eval-user", new[] { "agent:respond" }, "eval-tenant"));
        var authorizer = new DenyByDefaultApplicationAuthorizer(new InMemoryResourceOwnershipLookup());
        var orchestrator = new AgentOrchestrator(
            new MockModelProvider(),
            authorizer,
            new PromptRegistry(promptVersion),
            new EfConversationStore(dbFactory),
            new InMemoryTenantUsageGuard());

        var response = await orchestrator.RespondAsync(
            new AgentRequest("Summarize how tenant isolation is enforced in this platform."),
            identity,
            CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(response.Message));
        Assert.Equal(promptVersion, response.PromptVersion);
        Assert.Equal("mock-v1", response.ModelVersion);
        Assert.True(response.PromptTokens > 0);
        Assert.True(response.CompletionTokens > 0);
    }

    [Fact]
    public async Task DatabaseInitializer_SeedsDefaultLocalDocumentsIdempotently()
    {
        await AgentPlatformDatabaseInitializer.InitializeAsync(dbFactory);
        await AgentPlatformDatabaseInitializer.InitializeAsync(dbFactory);

        var knowledge = new EfKnowledgeSearchStore(dbFactory);
        var results = await knowledge.SearchAsync("local", "platform");
        Assert.NotEmpty(results);
        Assert.Contains(results, item => item.Id == "platform.core");
    }

    private sealed class TestDbContextFactory(DbContextOptions<AgentPlatformDbContext> options) : IDbContextFactory<AgentPlatformDbContext>
    {
        public AgentPlatformDbContext CreateDbContext() => new(options);
    }
}
