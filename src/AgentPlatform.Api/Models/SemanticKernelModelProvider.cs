using System.Diagnostics;
using System.Net;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AgentPlatform.Api.Models;

/// <summary>
/// Adapts Semantic Kernel chat completion to the provider-neutral model contract
/// with capped transient retries and structured receipt telemetry.
/// </summary>
public sealed class SemanticKernelModelProvider(
    IChatCompletionService chatCompletionService,
    string pinnedModelId = "semantic-kernel",
    string providerName = "semantic-kernel",
    TimeSpan? timeout = null,
    int maxRetries = 2) : IModelProvider
{
    private readonly TimeSpan requestTimeout = timeout ?? TimeSpan.FromSeconds(30);
    private readonly int retryLimit = Math.Clamp(maxRetries, 0, 3);

    public string Name => providerName;

    public async Task<ModelCompletionResult> GenerateAsync(
        ModelCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserMessage);

        var history = new ChatHistory();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            history.AddSystemMessage(request.SystemPrompt);
        }

        foreach (var turn in request.History)
        {
            if (string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase))
            {
                history.AddAssistantMessage(turn.Content);
            }
            else if (string.Equals(turn.Role, "user", StringComparison.OrdinalIgnoreCase))
            {
                history.AddUserMessage(turn.Content);
            }
        }

        history.AddUserMessage(request.UserMessage);

        var executionSettings = new OpenAIPromptExecutionSettings
        {
            Temperature = request.Temperature,
            MaxTokens = request.MaxOutputTokens
        };

        var stopwatch = Stopwatch.StartNew();
        IReadOnlyList<ChatMessageContent>? messages = null;

        for (var attempt = 0; ; attempt++)
        {
            using var attemptTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attemptTimeout.CancelAfter(requestTimeout);
            try
            {
                messages = await chatCompletionService.GetChatMessageContentsAsync(
                    history,
                    executionSettings,
                    cancellationToken: attemptTimeout.Token);
                break;
            }
            catch (HttpOperationException ex) when (attempt < retryLimit && IsTransient(ex.StatusCode))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200 * (attempt + 1)), cancellationToken);
            }
            catch (HttpRequestException ex) when (attempt < retryLimit && IsTransient(ex.StatusCode))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200 * (attempt + 1)), cancellationToken);
            }
        }

        stopwatch.Stop();

        var first = messages?.FirstOrDefault();
        if (first is null || string.IsNullOrEmpty(first.Content))
        {
            throw new InvalidOperationException("The Semantic Kernel chat completion service returned no message content.");
        }

        var (promptTokens, completionTokens) = ExtractTokenUsage(first.Metadata);
        var resolvedModel = string.IsNullOrWhiteSpace(first.ModelId) ? pinnedModelId : first.ModelId;

        return new ModelCompletionResult(
            Content: first.Content,
            ProviderName: Name,
            PinnedModelId: pinnedModelId,
            ResolvedModelVersion: resolvedModel,
            PromptTokens: promptTokens,
            CompletionTokens: completionTokens,
            LatencyMs: stopwatch.ElapsedMilliseconds);
    }

    private static bool IsTransient(HttpStatusCode? statusCode) =>
        statusCode is HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    private static (int PromptTokens, int CompletionTokens) ExtractTokenUsage(IReadOnlyDictionary<string, object?>? metadata)
    {
        if (metadata is null || !metadata.TryGetValue("Usage", out var usage) || usage is null)
        {
            return (0, 0);
        }

        if (usage is OpenAI.Chat.ChatTokenUsage openAiUsage)
        {
            return (openAiUsage.InputTokenCount, openAiUsage.OutputTokenCount);
        }

        return (0, 0);
    }
}
