using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace AgentPlatform.Api.Tests.Models;

public sealed class ModelPlatformLayerTests
{
    [Fact]
    public void ModelProviderSettings_DefaultsToMockWhenUnconfigured()
    {
        var config = new ConfigurationBuilder().Build();
        var settings = ModelProviderSettings.Read(config);
        Assert.Equal(ModelProviderKind.Mock, settings.Kind);
    }

    [Theory]
    [InlineData("OpenAI", null, "sk-test-value", "ModelId")]
    [InlineData("OpenAI", "gpt-4o-latest", "sk-test-value", "pinned")]
    [InlineData("OpenAI", "latest", "sk-test-value", "pinned")]
    [InlineData("OpenAI", "gpt-4o-mini-2024-07-18", null, "ApiKey")]
    [InlineData("UnknownProvider", "gpt-4o-mini-2024-07-18", "sk-test-value", "Unsupported")]
    public void ModelProviderSettings_FailsClosedOnInvalidOrUnpinnedOpenAiConfig(string type, string? modelId, string? apiKey, string expectedFragment)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ModelProvider:Type"] = type,
                ["ModelProvider:ModelId"] = modelId,
                ["ModelProvider:ApiKey"] = apiKey
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() => ModelProviderSettings.Read(config));
        Assert.Contains(expectedFragment, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ModelProviderSettings_AcceptsPinnedOpenAiModelAndHttpsEndpoint()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ModelProvider:Type"] = "OpenAI",
                ["ModelProvider:ModelId"] = "gpt-4o-mini-2024-07-18",
                ["ModelProvider:ApiKey"] = "sk-test-placeholder",
                ["ModelProvider:Endpoint"] = "https://api.openai.com/v1",
                ["ModelProvider:TimeoutSeconds"] = "45",
                ["ModelProvider:MaxRetries"] = "1"
            })
            .Build();

        var settings = ModelProviderSettings.Read(config);

        Assert.Equal(ModelProviderKind.OpenAI, settings.Kind);
        Assert.Equal("gpt-4o-mini-2024-07-18", settings.ModelId);
        Assert.Equal(TimeSpan.FromSeconds(45), settings.Timeout);
        Assert.Equal(1, settings.MaxRetries);
    }

    [Fact]
    public void PromptRegistry_SupportsConfigSwitchRollbackAndRejectsUnknownVersions()
    {
        var v1 = PromptRegistry.FromConfiguration(new ConfigurationBuilder().Build()).GetActivePrompt();
        Assert.Equal("v1", v1.Version);

        var v2Config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Prompts:ActiveVersion"] = "v2" })
            .Build();
        var v2 = PromptRegistry.FromConfiguration(v2Config).GetActivePrompt();
        Assert.Equal("v2", v2.Version);
        Assert.NotEqual(v1.Template, v2.Template);

        var badConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Prompts:ActiveVersion"] = "v999" })
            .Build();
        Assert.Throws<InvalidOperationException>(() => PromptRegistry.FromConfiguration(badConfig));
    }

    [Fact]
    public void TenantUsageGuard_EnforcesPerTenantRateAndTokenBudgetsWithoutCrossTenantImpact()
    {
        var guard = new InMemoryTenantUsageGuard(maxRequestsPerMinute: 2, maxDailyTokensPerTenant: 100);

        Assert.True(guard.TryAcquireRequest("tenant-a").Allowed);
        Assert.True(guard.TryAcquireRequest("tenant-a").Allowed);
        Assert.False(guard.TryAcquireRequest("tenant-a").Allowed);

        // Tenant B remains unaffected by Tenant A's rate limit.
        Assert.True(guard.TryAcquireRequest("tenant-b").Allowed);
        guard.RecordUsage("tenant-b", 60, 50);
        var exhausted = guard.TryAcquireRequest("tenant-b");
        Assert.False(exhausted.Allowed);
        Assert.Contains("token budget", exhausted.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AgentOrchestrator_WindowsHistoryPropagatesReceiptAndEnforcesTenantGuard()
    {
        var identity = new AuthenticatedIdentity(new ValidatedIdentityData("user-1", new[] { "agent:respond" }, "tenant-a"));
        var authorizer = new Mock<IApplicationAuthorizer>();
        authorizer.Setup(a => a.IsAuthorizedAsync(identity, "agent:respond", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var turns = Enumerable.Range(1, 14)
            .Select(i => new ConversationMessage(i % 2 == 1 ? "user" : "assistant", $"turn-{i}", DateTimeOffset.UtcNow))
            .ToArray();
        var store = new Mock<IConversationStore>();
        store.Setup(s => s.GetAsync("user-1", "tenant-a", "conv-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConversationRecord("conv-1", "user-1", "tenant-a", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, turns, Array.Empty<ToolExecutionRecord>()));

        ModelCompletionRequest? captured = null;
        var model = new Mock<IModelProvider>();
        model.SetupGet(m => m.Name).Returns("openai");
        model.Setup(m => m.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()))
            .Callback<ModelCompletionRequest, CancellationToken>((req, _) => captured = req)
            .ReturnsAsync(new ModelCompletionResult("grounded answer", "openai", "gpt-4o-mini-2024-07-18", "gpt-4o-mini-2024-07-18", 120, 45, 88));

        var guard = new InMemoryTenantUsageGuard(maxRequestsPerMinute: 1, maxDailyTokensPerTenant: 10_000);
        var orchestrator = new AgentOrchestrator(model.Object, authorizer.Object, new PromptRegistry("v2"), store.Object, guard);

        var response = await orchestrator.RespondAsync(new AgentRequest("latest question", ConversationId: "conv-1"), identity, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal("v2", captured!.PromptVersion);
        Assert.Equal(AgentOrchestrator.MaxHistoryTurns, captured.History.Count);
        Assert.Equal("turn-5", captured.History[0].Content);
        Assert.Equal("turn-14", captured.History[^1].Content);

        Assert.Equal("grounded answer", response.Message);
        Assert.Equal("openai", response.ModelProvider);
        Assert.Equal("gpt-4o-mini-2024-07-18", response.ModelVersion);
        Assert.Equal("v2", response.PromptVersion);
        Assert.Equal(120, response.PromptTokens);
        Assert.Equal(45, response.CompletionTokens);
        Assert.Equal(88, response.LatencyMs);
        Assert.Equal(165, guard.GetUsage("tenant-a").TokensToday);

        await Assert.ThrowsAsync<TenantRateLimitExceededException>(() =>
            orchestrator.RespondAsync(new AgentRequest("second question"), identity, CancellationToken.None));
    }
}
