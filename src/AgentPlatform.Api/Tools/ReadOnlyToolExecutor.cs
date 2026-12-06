using System.Text.Json;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Tools;

/// <summary>Runs registered read-only tools backed by tenant-scoped data stores; cannot access arbitrary OS or network resources.</summary>
public sealed class ReadOnlyToolExecutor(
    ToolRegistry registry,
    IApplicationAuthorizer authorizer,
    IConversationStore? history = null,
    IKnowledgeSearchStore? knowledgeStore = null)
{
    private readonly IKnowledgeSearchStore searchStore = knowledgeStore ?? new InMemoryKnowledgeSearchStore();

    public async Task<JsonElement> ExecuteAsync(string toolId, JsonElement arguments, AuthenticatedIdentity? identity, CancellationToken cancellationToken, string? conversationId = null)
    {
        if (!string.Equals(toolId, "catalog.search", StringComparison.Ordinal)) throw new KeyNotFoundException("The requested tool is not registered.");
        if (!registry.TryGetDefinition(toolId, out var definition) || definition is null)
            throw new KeyNotFoundException("The requested tool is not registered.");
        if (definition.SideEffect != ToolSideEffect.ReadOnly)
            throw new InvalidOperationException("Only read-only tools can be executed by this executor.");
        if (registry.ValidateArguments(toolId, arguments).Count != 0)
            throw new ArgumentException("Tool arguments do not match the registered schema.", nameof(arguments));
        if (!await authorizer.IsAuthorizedAsync(identity, definition.RequiredPermission, cancellationToken: cancellationToken))
            throw new UnauthorizedAccessException("The identity is not authorized to execute this tool.");
        if (conversationId is not null && (history is null || await history.GetAsync(identity!.UserId, identity.TenantId, conversationId, cancellationToken) is null))
            throw new KeyNotFoundException("Conversation not found.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(definition.Timeout);
        timeout.Token.ThrowIfCancellationRequested();

        var query = arguments.GetProperty("query").GetString()!;
        var documents = await searchStore.SearchAsync(identity!.TenantId, query, maxResults: 20, timeout.Token);
        var matches = documents.Select(item => new { item.Id, item.Name, item.Description }).ToArray();
        var result = JsonSerializer.SerializeToElement(
            new { items = matches, ui = new { schemaVersion = "1.0", component = "catalog-results", props = new { items = matches } } },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (JsonSerializer.SerializeToUtf8Bytes(result).Length > definition.MaxOutputBytes)
            throw new InvalidOperationException("Tool output exceeded its configured size limit.");
        timeout.Token.ThrowIfCancellationRequested();
        if (history is not null) await history.RecordToolExecutionAsync(identity.UserId, identity.TenantId, conversationId, toolId, "succeeded", timeout.Token);
        return result;
    }
}
