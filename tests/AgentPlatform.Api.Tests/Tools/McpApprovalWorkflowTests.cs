using System.Text.Json;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Tools;
using Xunit;

namespace AgentPlatform.Api.Tests.Tools;

public sealed class McpApprovalWorkflowTests
{
    [Fact]
    public async Task ApprovalRequiresDifferentSameTenantAdministratorAndIsSingleUse()
    {
        var registry = ToolRegistryFactory.CreateLocalReadOnlyRegistry();
        var authorizer = new PermissionAuthorizer();
        var workflow = new McpApprovalWorkflow(registry, authorizer, new ReadOnlyToolExecutor(registry, authorizer));
        var requester = CreateIdentity("user-1", "tenant-a", "agent:respond");
        var admin = CreateIdentity("user-2", "tenant-a", "agent:admin", "agent:respond");
        using var args = JsonDocument.Parse("""{"query":"core"}""");
        var id = await workflow.RequestAsync("catalog.search", args.RootElement, requester, CancellationToken.None);

        var pending = await workflow.GetStatusAsync(id, requester, CancellationToken.None);
        Assert.Equal("pending", pending?.Status);
        Assert.Single(await workflow.ListPendingAsync(admin, CancellationToken.None));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => workflow.ApproveAsync(id, requester, CancellationToken.None));
        await workflow.ApproveAsync(id, admin, CancellationToken.None);
        Assert.Equal("approved", (await workflow.GetStatusAsync(id, requester, CancellationToken.None))?.Status);
        var result = await workflow.ExecuteApprovedAsync(id, requester, CancellationToken.None);
        Assert.Equal("platform.core", result.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Equal("consumed", (await workflow.GetStatusAsync(id, requester, CancellationToken.None))?.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.ExecuteApprovedAsync(id, requester, CancellationToken.None));
        Assert.Empty(await workflow.ListPendingAsync(admin, CancellationToken.None));
    }

    [Fact]
    public async Task ApprovalCannotCrossTenant()
    {
        var registry = ToolRegistryFactory.CreateLocalReadOnlyRegistry();
        var authorizer = new PermissionAuthorizer();
        var workflow = new McpApprovalWorkflow(registry, authorizer, new ReadOnlyToolExecutor(registry, authorizer));
        var requester = CreateIdentity("user-1", "tenant-a", "agent:respond");
        var admin = CreateIdentity("user-2", "tenant-b", "agent:admin");
        using var args = JsonDocument.Parse("""{"query":"core"}""");
        var id = await workflow.RequestAsync("catalog.search", args.RootElement, requester, CancellationToken.None);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => workflow.ApproveAsync(id, admin, CancellationToken.None));
    }

    private static AuthenticatedIdentity CreateIdentity(string user, string tenant, params string[] permissions)
    {
        var context = new AuthenticationContext();
        context.Establish(new ValidatedIdentityData(user, permissions, tenant, "https://issuer.example", user));
        return context.Identity!;
    }

    private sealed class PermissionAuthorizer : IApplicationAuthorizer
    {
        public ValueTask<bool> IsAuthorizedAsync(AuthenticatedIdentity? identity, string requiredPermission, ResourceReference? resource = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(identity is not null && resource is null && identity.Permissions.Contains(requiredPermission));
    }
}
