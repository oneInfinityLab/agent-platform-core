namespace AgentPlatform.Api.Models;

public sealed class MockModelProvider : IModelProvider
{
    public string Name => "mock";

    public Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult($"Mock response: {prompt}");
    }
}
