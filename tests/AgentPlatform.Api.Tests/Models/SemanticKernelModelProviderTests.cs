using System.Net;
using AgentPlatform.Api.Models;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Moq;
using Xunit;

namespace AgentPlatform.Api.Tests.Models;

public sealed class SemanticKernelModelProviderTests
{
    [Fact]
    public async Task GenerateAsync_MapsSystemPromptHistoryAndUserMessageAndReturnsReceipt()
    {
        var service = new Mock<IChatCompletionService>();
        service
            .Setup(completion => completion.GetChatMessageContentsAsync(
                It.Is<ChatHistory>(history =>
                    history.Count == 4 &&
                    history[0].Role == AuthorRole.System &&
                    history[0].Content == "system policy" &&
                    history[1].Role == AuthorRole.User &&
                    history[1].Content == "earlier q" &&
                    history[2].Role == AuthorRole.Assistant &&
                    history[2].Content == "earlier a" &&
                    history[3].Role == AuthorRole.User &&
                    history[3].Content == "hello"),
                It.IsAny<PromptExecutionSettings?>(),
                It.IsAny<Kernel?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ChatMessageContent>
            {
                new(AuthorRole.Assistant, "hello back", modelId: "gpt-4o-mini-2024-07-18")
            });

        var provider = new SemanticKernelModelProvider(service.Object, pinnedModelId: "gpt-4o-mini-2024-07-18", providerName: "openai");
        var request = new ModelCompletionRequest(
            SystemPrompt: "system policy",
            PromptVersion: "v1",
            History: new[] { new ModelChatTurn("user", "earlier q"), new ModelChatTurn("assistant", "earlier a") },
            UserMessage: "hello");

        var result = await provider.GenerateAsync(request, CancellationToken.None);

        Assert.Equal("openai", provider.Name);
        Assert.Equal("hello back", result.Content);
        Assert.Equal("gpt-4o-mini-2024-07-18", result.PinnedModelId);
        Assert.Equal("gpt-4o-mini-2024-07-18", result.ResolvedModelVersion);
        Assert.True(result.LatencyMs >= 0);
    }

    [Fact]
    public async Task GenerateAsync_ThrowsWhenServiceReturnsNoMessages()
    {
        var service = new Mock<IChatCompletionService>();
        service
            .Setup(completion => completion.GetChatMessageContentsAsync(
                It.IsAny<ChatHistory>(),
                It.IsAny<PromptExecutionSettings?>(),
                It.IsAny<Kernel?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ChatMessageContent>());

        var provider = new SemanticKernelModelProvider(service.Object);
        var request = new ModelCompletionRequest("sys", "v1", Array.Empty<ModelChatTurn>(), "hello");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GenerateAsync(request, CancellationToken.None));

        Assert.Contains("returned no message content", error.Message);
    }

    [Fact]
    public async Task GenerateAsync_RetriesTransient503UpToCapAndDoesNotRetry400()
    {
        var transientCalls = 0;
        var transientService = new Mock<IChatCompletionService>();
        transientService
            .Setup(c => c.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings?>(), It.IsAny<Kernel?>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                transientCalls++;
                if (transientCalls == 1)
                {
                    throw new HttpOperationException(HttpStatusCode.ServiceUnavailable, null, "unavailable", null);
                }

                return Task.FromResult<IReadOnlyList<ChatMessageContent>>(new List<ChatMessageContent> { new(AuthorRole.Assistant, "recovered") });
            });

        var transientProvider = new SemanticKernelModelProvider(transientService.Object, maxRetries: 2);
        var recovered = await transientProvider.GenerateAsync(new ModelCompletionRequest("sys", "v1", Array.Empty<ModelChatTurn>(), "hi"), CancellationToken.None);
        Assert.Equal("recovered", recovered.Content);
        Assert.Equal(2, transientCalls);

        var badRequestCalls = 0;
        var badRequestService = new Mock<IChatCompletionService>();
        badRequestService
            .Setup(c => c.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings?>(), It.IsAny<Kernel?>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                badRequestCalls++;
                throw new HttpOperationException(HttpStatusCode.BadRequest, null, "context_length_exceeded", null);
            });

        var nonRetryProvider = new SemanticKernelModelProvider(badRequestService.Object, maxRetries: 2);
        await Assert.ThrowsAsync<HttpOperationException>(() =>
            nonRetryProvider.GenerateAsync(new ModelCompletionRequest("sys", "v1", Array.Empty<ModelChatTurn>(), "hi"), CancellationToken.None));
        Assert.Equal(1, badRequestCalls);
    }
}
