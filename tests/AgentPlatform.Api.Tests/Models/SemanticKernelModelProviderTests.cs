using AgentPlatform.Api.Models;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Moq;
using Xunit;

namespace AgentPlatform.Api.Tests.Models;

public sealed class SemanticKernelModelProviderTests
{
    [Fact]
    public async Task GenerateAsync_MapsPromptAndReturnsAssistantContent()
    {
        var service = new Mock<IChatCompletionService>();
        service
            .Setup(completion => completion.GetChatMessageContentsAsync(
                It.Is<ChatHistory>(history =>
                    history.Count == 1 &&
                    history[0].Role == AuthorRole.User &&
                    history[0].Content == "hello"),
                It.IsAny<PromptExecutionSettings?>(),
                It.IsAny<Kernel?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ChatMessageContent>
            {
                new(AuthorRole.Assistant, "hello back")
            });

        var provider = new SemanticKernelModelProvider(service.Object);
        using var cancellation = new CancellationTokenSource();

        var result = await provider.GenerateAsync("hello", cancellation.Token);

        Assert.Equal("semantic-kernel", provider.Name);
        Assert.Equal("hello back", result);
        service.Verify(completion => completion.GetChatMessageContentsAsync(
            It.IsAny<ChatHistory>(),
            It.IsAny<PromptExecutionSettings?>(),
            It.IsAny<Kernel?>(),
            cancellation.Token), Times.Once);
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

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GenerateAsync("hello", CancellationToken.None));

        Assert.Contains("returned no message content", error.Message);
    }
}
