using System.Text.Json;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Tools;
using Xunit;

namespace AgentPlatform.Api.Tests.Tools;

public sealed class ReadOnlyToolExecutorTests
{
    [Fact]
    public async Task ExecuteAsync_AuthorizedIdentityGetsCatalogResults()
    {
        var executor = new ReadOnlyToolExecutor(ToolRegistryFactory.CreateLocalReadOnlyRegistry(), new PermissionAuthorizer());
        var identity = CreateIdentity("agent:respond");
        using var arguments = JsonDocument.Parse("""{"query":"schema"}""");

        var result = await executor.ExecuteAsync("catalog.search", arguments.RootElement, identity, CancellationToken.None);

        Assert.Equal(JsonValueKind.Array, result.GetProperty("items").ValueKind);
        Assert.Equal("platform.genui", result.GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task ExecuteAsync_DeniesMissingIdentityOrPermission()
    {
        var executor = new ReadOnlyToolExecutor(ToolRegistryFactory.CreateLocalReadOnlyRegistry(), new PermissionAuthorizer());
        using var arguments = JsonDocument.Parse("""{"query":"core"}""");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => executor.ExecuteAsync("catalog.search", arguments.RootElement, null, CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => executor.ExecuteAsync("catalog.search", arguments.RootElement, CreateIdentity("agent:user"), CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_RejectsInvalidArgumentsAndUnknownTool()
    {
        var executor = new ReadOnlyToolExecutor(ToolRegistryFactory.CreateLocalReadOnlyRegistry(), new PermissionAuthorizer());
        using var arguments = JsonDocument.Parse("""{"query":"","extra":true}""");

        await Assert.ThrowsAsync<ArgumentException>(() => executor.ExecuteAsync("catalog.search", arguments.RootElement, CreateIdentity("agent:respond"), CancellationToken.None));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => executor.ExecuteAsync("unknown", arguments.RootElement, CreateIdentity("agent:respond"), CancellationToken.None));
    }

    private static AuthenticatedIdentity CreateIdentity(params string[] permissions)
    {
        var context = new AuthenticationContext();
        context.Establish(new ValidatedIdentityData("issuer|subject", permissions, "tenant-a", "https://issuer.example", "subject"));
        return context.Identity!;
    }

    private sealed class PermissionAuthorizer : IApplicationAuthorizer
    {
        public ValueTask<bool> IsAuthorizedAsync(AuthenticatedIdentity? identity, string requiredPermission, ResourceReference? resource = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(identity is not null && identity.Permissions.Contains(requiredPermission) && resource is null);
    }
}
