namespace AgentPlatform.Api.Models;

public sealed record ModelChatTurn(string Role, string Content);

public sealed record ModelCompletionRequest(
    string SystemPrompt,
    string PromptVersion,
    IReadOnlyList<ModelChatTurn> History,
    string UserMessage,
    int MaxOutputTokens = 1024,
    double Temperature = 0.2);

public sealed record ModelCompletionResult(
    string Content,
    string ProviderName,
    string PinnedModelId,
    string ResolvedModelVersion,
    int PromptTokens,
    int CompletionTokens,
    long LatencyMs);
