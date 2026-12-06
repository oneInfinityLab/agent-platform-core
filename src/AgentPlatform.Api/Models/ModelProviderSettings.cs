using Microsoft.Extensions.Configuration;

namespace AgentPlatform.Api.Models;

public enum ModelProviderKind
{
    Mock,
    OpenAI
}

/// <summary>Immutable, fail-closed model provider configuration.</summary>
public sealed class ModelProviderSettings
{
    private ModelProviderSettings(
        ModelProviderKind kind,
        string? modelId,
        string? apiKey,
        Uri? endpoint,
        TimeSpan timeout,
        int maxRetries)
    {
        Kind = kind;
        ModelId = modelId;
        ApiKey = apiKey;
        Endpoint = endpoint;
        Timeout = timeout;
        MaxRetries = maxRetries;
    }

    public ModelProviderKind Kind { get; }
    public string? ModelId { get; }
    public string? ApiKey { get; }
    public Uri? Endpoint { get; }
    public TimeSpan Timeout { get; }
    public int MaxRetries { get; }

    public static ModelProviderSettings Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection("ModelProvider");
        var rawType = section["Type"]?.Trim();
        if (string.IsNullOrEmpty(rawType) || string.Equals(rawType, "Mock", StringComparison.OrdinalIgnoreCase))
        {
            return new ModelProviderSettings(ModelProviderKind.Mock, "mock-v1", null, null, TimeSpan.FromSeconds(30), 0);
        }

        if (!string.Equals(rawType, "OpenAI", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsupported ModelProvider:Type '{rawType}'. Supported values are 'Mock' and 'OpenAI'.");
        }

        var modelId = section["ModelId"]?.Trim();
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new InvalidOperationException("ModelProvider:ModelId is required when ModelProvider:Type is OpenAI.");
        }

        if (IsUnpinnedAlias(modelId))
        {
            throw new InvalidOperationException("ModelProvider:ModelId must be a pinned model version, not a floating 'latest' alias.");
        }

        var apiKey = section["ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("ModelProvider:ApiKey is required when ModelProvider:Type is OpenAI. Supply it via dotnet user-secrets or environment variables.");
        }

        Uri? endpoint = null;
        var rawEndpoint = section["Endpoint"]?.Trim();
        if (!string.IsNullOrWhiteSpace(rawEndpoint))
        {
            if (!Uri.TryCreate(rawEndpoint, UriKind.Absolute, out var parsed) ||
                !string.IsNullOrEmpty(parsed.UserInfo) ||
                !string.IsNullOrEmpty(parsed.Query) ||
                !string.IsNullOrEmpty(parsed.Fragment) ||
                (parsed.Scheme != Uri.UriSchemeHttps && !(parsed.Scheme == Uri.UriSchemeHttp && parsed.IsLoopback)))
            {
                throw new InvalidOperationException("ModelProvider:Endpoint must be an absolute HTTPS URI (or loopback HTTP URI for local testing) without credentials, query, or fragment.");
            }

            endpoint = parsed;
        }

        var timeoutSeconds = 30;
        if (int.TryParse(section["TimeoutSeconds"], out var configuredTimeout))
        {
            if (configuredTimeout is < 1 or > 120)
            {
                throw new InvalidOperationException("ModelProvider:TimeoutSeconds must be between 1 and 120.");
            }

            timeoutSeconds = configuredTimeout;
        }

        var maxRetries = 2;
        if (int.TryParse(section["MaxRetries"], out var configuredRetries))
        {
            if (configuredRetries is < 0 or > 3)
            {
                throw new InvalidOperationException("ModelProvider:MaxRetries must be between 0 and 3.");
            }

            maxRetries = configuredRetries;
        }

        return new ModelProviderSettings(
            ModelProviderKind.OpenAI,
            modelId,
            apiKey,
            endpoint,
            TimeSpan.FromSeconds(timeoutSeconds),
            maxRetries);
    }

    private static bool IsUnpinnedAlias(string modelId) =>
        string.Equals(modelId, "latest", StringComparison.OrdinalIgnoreCase) ||
        modelId.EndsWith("-latest", StringComparison.OrdinalIgnoreCase);
}
