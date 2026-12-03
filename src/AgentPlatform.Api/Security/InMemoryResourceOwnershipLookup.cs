using System.Collections.Frozen;

namespace AgentPlatform.Api.Security;

/// <summary>Immutable synthetic ownership store for local development and tests.</summary>
public sealed class InMemoryResourceOwnershipLookup : IResourceOwnershipLookup
{
    private readonly IReadOnlyDictionary<(string ResourceType, string ResourceId), ResourceOwnership> ownership;

    public InMemoryResourceOwnershipLookup(IEnumerable<ResourceOwnership>? entries = null)
    {
        var values = (entries ?? Array.Empty<ResourceOwnership>()).ToArray();
        if (values.Any(entry => string.IsNullOrWhiteSpace(entry.ResourceType) ||
                                string.IsNullOrWhiteSpace(entry.ResourceId) ||
                                string.IsNullOrWhiteSpace(entry.OwnerUserId)))
        {
            throw new ArgumentException("Resource ownership entries require a type, identifier, and owner.", nameof(entries));
        }

        ownership = values.ToFrozenDictionary(entry => (entry.ResourceType, entry.ResourceId));
    }

    public ValueTask<ResourceOwnership?> FindOwnershipAsync(ResourceReference resource, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ownership.TryGetValue((resource.ResourceType, resource.ResourceId), out var result);
        return ValueTask.FromResult(result);
    }
}
