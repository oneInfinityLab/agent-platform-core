namespace AgentPlatform.Api.Models;

public interface IModelProvider
{
    string Name { get; }

    Task<ModelCompletionResult> GenerateAsync(ModelCompletionRequest request, CancellationToken cancellationToken);
}
