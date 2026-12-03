using AgentPlatform.Api.Security;
using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using Moq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AgentPlatform.Api.Tests.Security;

public sealed class AuthorizationTests
{
    private readonly DenyByDefaultApplicationAuthorizer _authorizer = new();

    [Fact]
    public async Task Orchestrator_rechecks_authorization_before_calling_model()
    {
        var model = new Mock<IModelProvider>(MockBehavior.Strict);
        var orchestrator = new AgentOrchestrator(model.Object, _authorizer);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            orchestrator.RespondAsync(new AgentRequest("hello"), Identity("user-a", "resource:read"), CancellationToken.None));

        model.Verify(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    [Fact]
    public async Task Missing_identity_is_denied() =>
        Assert.False(await _authorizer.IsAuthorizedAsync(null, "agent:respond"));

    [Fact]
    public async Task Identity_without_required_permission_is_denied() =>
        Assert.False(await _authorizer.IsAuthorizedAsync(Identity("user-a", "resource:read"), "agent:respond"));

    [Fact]
    public async Task Resource_owned_by_another_user_is_denied() =>
        Assert.False(await _authorizer.IsAuthorizedAsync(Identity("user-a", "resource:read", "tenant-1"), "resource:read", new("document", "doc-1", "user-b", "tenant-1")));

    [Fact]
    public async Task Resource_within_user_and_tenant_scope_is_allowed() =>
        Assert.True(await _authorizer.IsAuthorizedAsync(Identity("user-a", "resource:read", "tenant-1"), "resource:read", new("document", "doc-1", "user-a", "tenant-1")));

    [Fact]
    public async Task Resource_in_another_tenant_is_denied() =>
        Assert.False(await _authorizer.IsAuthorizedAsync(Identity("user-a", "resource:read", "tenant-1"), "resource:read", new("document", "doc-1", "user-a", "tenant-2")));

    [Fact]
    public async Task Invalid_or_missing_bearer_identity_is_not_established()
    {
        var context = new AuthenticationContext();
        var middleware = new RequestAuthenticationMiddleware(new InvalidTokenValidator(), context);
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = "Bearer invalid";
        await middleware.InvokeAsync(http, _ => Task.CompletedTask);
        Assert.Null(context.Identity);
    }

    [Fact]
    public async Task Request_body_identity_fields_cannot_override_trusted_identity()
    {
        var trusted = Identity("trusted-user", "agent:respond");
        var context = new AuthenticationContext();
        var middleware = new RequestAuthenticationMiddleware(new FixedTokenValidator(trusted), context);
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = "Bearer valid";
        http.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"message\":\"hello\",\"userId\":\"admin\",\"role\":\"administrator\",\"tenantId\":\"other\"}"));
        await middleware.InvokeAsync(http, _ => Task.CompletedTask);
        Assert.Same(trusted, context.Identity);
        Assert.Equal("trusted-user", context.Identity!.UserId);
        Assert.DoesNotContain("administrator", context.Identity.Permissions);
    }

    [Fact]
    public void Unauthenticated_unsafe_binding_is_rejected()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:5080" }).Build();
        Assert.Throws<InvalidOperationException>(() => ApiNetworkBindingPolicy.ValidateAndConfigure(WebApplication.CreateBuilder().WebHost, configuration));
    }

    [Fact]
    public void Unsafe_host_level_url_is_rejected()
    {
        var host = WebApplication.CreateBuilder().WebHost;
        host.UseSetting(WebHostDefaults.ServerUrlsKey, "http://0.0.0.0:5080");
        Assert.Throws<InvalidOperationException>(() => ApiNetworkBindingPolicy.ValidateAndConfigure(host, new ConfigurationBuilder().Build()));
    }
    [Fact]
    public void Unauthenticated_ports_only_binding_is_rejected()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["http_ports"] = "5080" }).Build();
        Assert.Throws<InvalidOperationException>(() => ApiNetworkBindingPolicy.ValidateAndConfigure(WebApplication.CreateBuilder().WebHost, configuration));
    }

    [Fact]
    public void Unauthenticated_default_binding_is_explicit_loopback()
    {
        var host = WebApplication.CreateBuilder().WebHost;
        ApiNetworkBindingPolicy.ValidateAndConfigure(host, new ConfigurationBuilder().Build());
        Assert.Equal(ApiNetworkBindingPolicy.DefaultLoopbackUrl, host.GetSetting(WebHostDefaults.ServerUrlsKey));
    }

    [Fact]
    public void Configuration_flag_does_not_bypass_missing_trusted_adapter()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:5080", ["Authentication:Enabled"] = "true" }).Build();
        Assert.Throws<InvalidOperationException>(() => ApiNetworkBindingPolicy.ValidateAndConfigure(WebApplication.CreateBuilder().WebHost, configuration));
    }

    [Fact]
    public void Explicitly_configured_trusted_adapter_allows_external_binding()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:5080" }).Build();
        ApiNetworkBindingPolicy.ValidateAndConfigure(WebApplication.CreateBuilder().WebHost, configuration, trustedAuthenticationConfigured: true);
    }
    private static AuthenticatedIdentity Identity(string user, string permission, string? tenant = null) => new(user, new[] { permission }, tenant);

    private sealed class InvalidTokenValidator : IRequestIdentityValidator
    {
        public ValueTask<AuthenticatedIdentity?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken) => ValueTask.FromResult<AuthenticatedIdentity?>(null);
    }

    private sealed class FixedTokenValidator(AuthenticatedIdentity identity) : IRequestIdentityValidator
    {
        public ValueTask<AuthenticatedIdentity?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken) => ValueTask.FromResult<AuthenticatedIdentity?>(token == "valid" ? identity : null);
    }
}
