using System.Text.Json;
using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Tools;

/// <summary>Single-use, bounded in-memory approval gate for the local MCP demonstration.</summary>
public sealed class McpApprovalWorkflow(ToolRegistry registry, IApplicationAuthorizer authorizer, ReadOnlyToolExecutor executor)
{
    private const int MaxPendingApprovals = 1024;
    private static readonly TimeSpan ApprovalLifetime = TimeSpan.FromMinutes(10);
    private readonly object sync = new();
    private readonly Dictionary<Guid, Approval> approvals = new();

    public async Task<Guid> RequestAsync(string toolId, JsonElement arguments, AuthenticatedIdentity? requester, CancellationToken cancellationToken, string? conversationId = null)
    {
        if (requester is null) throw new UnauthorizedAccessException();
        if (!registry.TryGetDefinition(toolId, out var definition) || definition is null || definition.SideEffect != ToolSideEffect.ReadOnly)
            throw new KeyNotFoundException();
        if (registry.ValidateArguments(toolId, arguments).Count != 0) throw new ArgumentException("Invalid tool arguments.");
        if (!await authorizer.IsAuthorizedAsync(requester, definition.RequiredPermission, cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        lock (sync)
        {
            foreach (var expiredId in approvals.Where(pair => pair.Value.ExpiresAt <= DateTimeOffset.UtcNow || pair.Value.Consumed).Select(pair => pair.Key).ToArray()) approvals.Remove(expiredId);
            if (approvals.Count >= MaxPendingApprovals) throw new InvalidOperationException("The pending approval limit was reached.");
            var id = Guid.NewGuid();
            approvals[id] = new Approval(toolId, arguments.Clone(), requester.UserId, requester.TenantId, conversationId, DateTimeOffset.UtcNow.Add(ApprovalLifetime));
            return id;
        }
    }

    public async Task<IReadOnlyList<McpApprovalSummary>> ListPendingAsync(AuthenticatedIdentity? administrator, CancellationToken cancellationToken)
    {
        if (administrator is null || !await authorizer.IsAuthorizedAsync(administrator, "agent:admin", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        lock (sync)
        {
            var now = DateTimeOffset.UtcNow;
            return approvals.Where(pair => string.Equals(pair.Value.TenantId, administrator.TenantId, StringComparison.Ordinal) && !pair.Value.Consumed && !pair.Value.Approved && pair.Value.ExpiresAt > now)
                .Select(pair => new McpApprovalSummary(pair.Key.ToString("D"), pair.Value.ToolId, "pending", pair.Value.ExpiresAt, pair.Value.RequesterUserId)).ToArray();
        }
    }

    public async Task<McpApprovalSummary?> GetStatusAsync(Guid approvalId, AuthenticatedIdentity? identity, CancellationToken cancellationToken)
    {
        if (identity is null || !await authorizer.IsAuthorizedAsync(identity, "agent:respond", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        lock (sync)
        {
            if (!approvals.TryGetValue(approvalId, out var approval)) return null;
            if (!string.Equals(approval.RequesterUserId, identity.UserId, StringComparison.Ordinal) || !string.Equals(approval.TenantId, identity.TenantId, StringComparison.Ordinal)) throw new UnauthorizedAccessException();
            return Summary(approvalId, approval);
        }
    }

    public async Task ApproveAsync(Guid approvalId, AuthenticatedIdentity? approver, CancellationToken cancellationToken)
    {
        if (approver is null || !await authorizer.IsAuthorizedAsync(approver, "agent:admin", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        lock (sync)
        {
            if (!approvals.TryGetValue(approvalId, out var approval) || approval.ExpiresAt <= DateTimeOffset.UtcNow ||
                string.Equals(approval.RequesterUserId, approver.UserId, StringComparison.Ordinal) ||
                !string.Equals(approval.TenantId, approver.TenantId, StringComparison.Ordinal)) throw new UnauthorizedAccessException();
            if (approval.Approved || approval.Consumed) throw new InvalidOperationException("Approval is no longer pending.");
            approval.Approved = true;
        }
    }

    public async Task<JsonElement> ExecuteApprovedAsync(Guid approvalId, AuthenticatedIdentity? requester, CancellationToken cancellationToken)
    {
        if (requester is null) throw new UnauthorizedAccessException();
        Approval approval;
        lock (sync)
        {
            if (!approvals.TryGetValue(approvalId, out approval!)) throw new KeyNotFoundException();
            if (!string.Equals(approval.RequesterUserId, requester.UserId, StringComparison.Ordinal) ||
                !string.Equals(approval.TenantId, requester.TenantId, StringComparison.Ordinal)) throw new UnauthorizedAccessException();
            if (approval.ExpiresAt <= DateTimeOffset.UtcNow || !approval.Approved || approval.Consumed) throw new InvalidOperationException("Approval is not executable.");
            approval.Consumed = true;
        }
        try { return await executor.ExecuteAsync(approval.ToolId, approval.Arguments, requester, cancellationToken, approval.ConversationId); }
        finally { lock (sync) { approval.Completed = true; } }
    }

    private static McpApprovalSummary Summary(Guid id, Approval approval)
    {
        var status = approval.Consumed ? (approval.Completed ? "consumed" : "executing") : approval.ExpiresAt <= DateTimeOffset.UtcNow ? "expired" : approval.Approved ? "approved" : "pending";
        return new McpApprovalSummary(id.ToString("D"), approval.ToolId, status, approval.ExpiresAt);
    }

    private sealed class Approval(string toolId, JsonElement arguments, string requesterUserId, string? tenantId, string? conversationId, DateTimeOffset expiresAt)
    {
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public string ToolId { get; } = toolId;
        public JsonElement Arguments { get; } = arguments;
        public string RequesterUserId { get; } = requesterUserId;
        public string? TenantId { get; } = tenantId;
        public string? ConversationId { get; } = conversationId;
        public bool Approved { get; set; }
        public bool Consumed { get; set; }
        public bool Completed { get; set; }
    }
}
