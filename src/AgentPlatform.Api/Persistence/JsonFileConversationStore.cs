using System.Text.Json;

namespace AgentPlatform.Api.Persistence;

/// <summary>Single-process local persistence provider. It stores only authenticated-owner-scoped history.</summary>
public sealed class JsonFileConversationStore(string path) : IConversationStore
{
    private const int CurrentSchemaVersion = 1;
    private const int MaxDocumentBytes = 4 * 1024 * 1024;
    private const int MaxConversations = 2_000;
    private const int MaxToolEvents = 10_000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly string fullPath = Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("A persistence file path is required.", nameof(path)) : path);
    private Document document = new();
    private bool loaded;

    public async Task<ConversationRecord> AppendTurnAsync(string ownerUserId, string? tenantId, string? conversationId, string userMessage, string assistantMessage, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            ConversationRecord conversation;
            if (conversationId is null)
            {
                if (document.Conversations.Count >= MaxConversations) throw new InvalidOperationException("The local conversation limit was reached.");
                var now = DateTimeOffset.UtcNow;
                conversation = new ConversationRecord(Guid.NewGuid().ToString("N"), ownerUserId, tenantId, now, now, Array.Empty<ConversationMessage>(), Array.Empty<ToolExecutionRecord>());
            }
            else
            {
                var index = document.Conversations.FindIndex(item => item.Id == conversationId && item.OwnerUserId == ownerUserId && item.TenantId == tenantId);
                if (index < 0) throw new KeyNotFoundException("Conversation not found.");
                conversation = document.Conversations[index];
            }
            var created = conversation with
            {
                UpdatedAt = DateTimeOffset.UtcNow,
                Messages = conversation.Messages.Concat(new[]
                {
                    new ConversationMessage("user", userMessage, DateTimeOffset.UtcNow),
                    new ConversationMessage("assistant", assistantMessage, DateTimeOffset.UtcNow)
                }).ToArray()
            };
            if (conversationId is null) document.Conversations.Add(created);
            else document.Conversations[document.Conversations.FindIndex(item => item.Id == conversationId)] = created;
            await SaveAsync(cancellationToken);
            return created;
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<ConversationRecord>> ListAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { await EnsureLoadedAsync(cancellationToken); return document.Conversations.Where(item => item.OwnerUserId == ownerUserId && item.TenantId == tenantId).OrderByDescending(item => item.UpdatedAt).ToArray(); }
        finally { gate.Release(); }
    }

    public async Task<ConversationRecord?> GetAsync(string ownerUserId, string? tenantId, string conversationId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { await EnsureLoadedAsync(cancellationToken); return document.Conversations.SingleOrDefault(item => item.Id == conversationId && item.OwnerUserId == ownerUserId && item.TenantId == tenantId); }
        finally { gate.Release(); }
    }

    public async Task<ConversationRecord> CreateAsync(string ownerUserId, string? tenantId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            if (document.Conversations.Count >= MaxConversations) throw new InvalidOperationException("The local conversation limit was reached.");
            var now = DateTimeOffset.UtcNow;
            var conversation = new ConversationRecord(Guid.NewGuid().ToString("N"), ownerUserId, tenantId, now, now, Array.Empty<ConversationMessage>(), Array.Empty<ToolExecutionRecord>());
            document.Conversations.Add(conversation);
            await SaveAsync(cancellationToken);
            return conversation;
        }
        finally { gate.Release(); }
    }

    public async Task RecordToolExecutionAsync(string ownerUserId, string? tenantId, string? conversationId, string toolId, string outcome, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            if (conversationId is not null)
            {
                var index = document.Conversations.FindIndex(item => item.Id == conversationId && item.OwnerUserId == ownerUserId && item.TenantId == tenantId);
                if (index < 0) throw new KeyNotFoundException("Conversation not found.");
                var conversation = document.Conversations[index];
                var executions = (conversation.ToolExecutions ?? Array.Empty<ToolExecutionRecord>()).Append(new ToolExecutionRecord(toolId, outcome, DateTimeOffset.UtcNow)).ToArray();
                if (executions.Length > MaxToolEvents) executions = executions[^MaxToolEvents..];
                document.Conversations[index] = conversation with { UpdatedAt = DateTimeOffset.UtcNow, ToolExecutions = executions };
            }
            else
            {
                document.ToolExecutions.Add(new ToolExecution(toolId, ownerUserId, tenantId, outcome, DateTimeOffset.UtcNow));
                if (document.ToolExecutions.Count > MaxToolEvents) document.ToolExecutions.RemoveRange(0, document.ToolExecutions.Count - MaxToolEvents);
            }
            await SaveAsync(cancellationToken);
        }
        finally { gate.Release(); }
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (loaded) return;
        if (File.Exists(fullPath))
        {
            var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
            if (bytes.Length > MaxDocumentBytes) throw new InvalidDataException("Local persistence data exceeds its configured limit.");
            document = JsonSerializer.Deserialize<Document>(bytes, JsonOptions) ?? throw new InvalidDataException("Local persistence data is invalid.");
            if (document.SchemaVersion != CurrentSchemaVersion) throw new InvalidDataException("Local persistence schema version is unsupported.");
        }
        loaded = true;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
        if (bytes.Length > MaxDocumentBytes) throw new InvalidOperationException("Local persistence size limit was reached.");
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporaryPath = fullPath + ".tmp";
        await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 16_384, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        File.Move(temporaryPath, fullPath, true);
    }

    private sealed class Document
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public List<ConversationRecord> Conversations { get; set; } = new();
        public List<ToolExecution> ToolExecutions { get; set; } = new();
    }
    private sealed record ToolExecution(string ToolId, string OwnerUserId, string? TenantId, string Outcome, DateTimeOffset CreatedAt);
}
