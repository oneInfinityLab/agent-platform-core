namespace AgentPlatform.Api.Models;

public interface IModelProvider
{
    string Name { get; }

    Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken);
}
