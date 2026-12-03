using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace AgentPlatform.Api.Models;

/// <summary>
/// Adapts Semantic Kernel chat completion to the provider-neutral model contract.
/// A host must register its chosen <see cref="IChatCompletionService"/> implementation.
/// </summary>
public sealed class SemanticKernelModelProvider(
    IChatCompletionService chatCompletionService) : IModelProvider
{
    public string Name => "semantic-kernel";

    public async Task<string> GenerateAsync(
        string prompt,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        var history = new ChatHistory();
        history.AddUserMessage(prompt);

        var messages = await chatCompletionService.GetChatMessageContentsAsync(
            history,
            cancellationToken: cancellationToken);

        return messages.FirstOrDefault()?.Content
            ?? throw new InvalidOperationException(
                "The Semantic Kernel chat completion service returned no message content.");
    }
}
