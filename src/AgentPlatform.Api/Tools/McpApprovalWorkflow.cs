using System.Text.Json;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;

namespace AgentPlatform.Api.Tools;

/// <summary>Single-use, bounded approval gate for the local MCP workflow backed by IApprovalStore.</summary>
public sealed class McpApprovalWorkflow(
    ToolRegistry registry,
    IApplicationAuthorizer authorizer,
    ReadOnlyToolExecutor executor,
    IApprovalStore? approvalStore = null)
{
    private static readonly TimeSpan ApprovalLifetime = TimeSpan.FromMinutes(10);
    private readonly IApprovalStore store = approvalStore ?? new InMemoryApprovalStore();

    public async Task<Guid> RequestAsync(string toolId, JsonElement arguments, AuthenticatedIdentity? requester, CancellationToken cancellationToken, string? conversationId = null)
    {
        if (requester is null) throw new UnauthorizedAccessException();
        if (!registry.TryGetDefinition(toolId, out var definition) || definition is null || definition.SideEffect != ToolSideEffect.ReadOnly)
            throw new KeyNotFoundException();
        if (registry.ValidateArguments(toolId, arguments).Count != 0) throw new ArgumentException("Invalid tool arguments.");
        if (!await authorizer.IsAuthorizedAsync(requester, definition.RequiredPermission, cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();

        var id = Guid.NewGuid();
        var record = new ApprovalRecord(
            ApprovalId: id,
            ToolId: toolId,
            ArgumentsJson: arguments.GetRawText(),
            RequesterUserId: requester.UserId,
            TenantId: requester.TenantId,
            ConversationId: conversationId,
            ExpiresAt: DateTimeOffset.UtcNow.Add(ApprovalLifetime),
            Approved: false,
            Consumed: false,
            Completed: false);
        await store.CreateAsync(record, cancellationToken);
        return id;
    }

    public async Task<IReadOnlyList<McpApprovalSummary>> ListPendingAsync(AuthenticatedIdentity? administrator, CancellationToken cancellationToken)
    {
        if (administrator is null || !await authorizer.IsAuthorizedAsync(administrator, "agent:admin", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        var pending = await store.ListPendingForTenantAsync(administrator.TenantId, DateTimeOffset.UtcNow, cancellationToken);
        return pending
            .Select(item => new McpApprovalSummary(item.ApprovalId.ToString("D"), item.ToolId, "pending", item.ExpiresAt, item.RequesterUserId))
            .ToArray();
    }

    public async Task<McpApprovalSummary?> GetStatusAsync(Guid approvalId, AuthenticatedIdentity? identity, CancellationToken cancellationToken)
    {
        if (identity is null || !await authorizer.IsAuthorizedAsync(identity, "agent:respond", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        var record = await store.GetAsync(approvalId, cancellationToken);
        if (record is null) return null;
        if (!string.Equals(record.RequesterUserId, identity.UserId, StringComparison.Ordinal) ||
            !string.Equals(record.TenantId, identity.TenantId, StringComparison.Ordinal)) throw new UnauthorizedAccessException();
        return Summary(record);
    }

    public async Task ApproveAsync(Guid approvalId, AuthenticatedIdentity? approver, CancellationToken cancellationToken)
    {
        if (approver is null || !await authorizer.IsAuthorizedAsync(approver, "agent:admin", cancellationToken: cancellationToken)) throw new UnauthorizedAccessException();
        var outcome = await store.TryApproveAsync(approvalId, approver.UserId, approver.TenantId, DateTimeOffset.UtcNow, cancellationToken);
        if (outcome == ApprovalMutationOutcome.Forbidden || outcome == ApprovalMutationOutcome.NotFound) throw new UnauthorizedAccessException();
        if (outcome == ApprovalMutationOutcome.Conflict) throw new InvalidOperationException("Approval is no longer pending.");
    }

    public async Task<JsonElement> ExecuteApprovedAsync(Guid approvalId, AuthenticatedIdentity? requester, CancellationToken cancellationToken)
    {
        if (requester is null) throw new UnauthorizedAccessException();
        var (outcome, record) = await store.TryConsumeForExecutionAsync(approvalId, requester.UserId, requester.TenantId, DateTimeOffset.UtcNow, cancellationToken);
        if (outcome == ApprovalMutationOutcome.NotFound) throw new KeyNotFoundException();
        if (outcome == ApprovalMutationOutcome.Forbidden) throw new UnauthorizedAccessException();
        if (outcome == ApprovalMutationOutcome.Conflict || record is null) throw new InvalidOperationException("Approval is not executable.");

        try
        {
            using var doc = JsonDocument.Parse(record.ArgumentsJson);
            return await executor.ExecuteAsync(record.ToolId, doc.RootElement, requester, cancellationToken, record.ConversationId);
        }
        finally
        {
            await store.MarkCompletedAsync(approvalId, cancellationToken);
        }
    }

    private static McpApprovalSummary Summary(ApprovalRecord approval)
    {
        var status = approval.Consumed
            ? (approval.Completed ? "consumed" : "executing")
            : approval.ExpiresAt <= DateTimeOffset.UtcNow
                ? "expired"
                : approval.Approved ? "approved" : "pending";
        return new McpApprovalSummary(approval.ApprovalId.ToString("D"), approval.ToolId, status, approval.ExpiresAt);
    }
}
