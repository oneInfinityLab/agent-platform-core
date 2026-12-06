namespace AgentPlatform.Api.Models;

public sealed class MockModelProvider : IModelProvider
{
    public string Name => "mock";

    public Task<ModelCompletionResult> GenerateAsync(ModelCompletionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserMessage);
        cancellationToken.ThrowIfCancellationRequested();

        var content = $"Mock response: {request.UserMessage}";
        var promptChars = request.SystemPrompt.Length + request.UserMessage.Length + request.History.Sum(t => t.Content.Length);
        var promptTokens = Math.Max(1, promptChars / 4);
        var completionTokens = Math.Max(1, content.Length / 4);

        return Task.FromResult(new ModelCompletionResult(
            Content: content,
            ProviderName: Name,
            PinnedModelId: "mock-v1",
            ResolvedModelVersion: "mock-v1",
            PromptTokens: promptTokens,
            CompletionTokens: completionTokens,
            LatencyMs: 0));
    }
}
