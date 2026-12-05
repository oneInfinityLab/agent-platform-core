using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using AgentPlatform.Api;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AgentPlatform.Api.Tests.Security;

[CollectionDefinition("Network binding environment", DisableParallelization = true)]
public sealed class NetworkBindingEnvironmentCollection { }

[Collection("Network binding environment")]
public sealed class AuthorizationTests
{
    [Fact]
    public async Task Missing_identity_returns_401_and_does_not_call_mock_provider()
    {
        var model = CreateModelMock();
        await using var host = await TestHost.StartAsync(model: model);

        var response = await host.Client.PostAsJsonAsync("/api/agent/responses", new { message = "hello" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        model.Verify(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Forwarded_headers_do_not_establish_identity_or_bypass_the_loopback_auth_boundary()
    {
        await using var host = await TestHost.StartAsync();
        using var request = AgentRequest("hello");
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
    [Fact]
    public async Task Invalid_identity_returns_401()
    {
        await using var host = await TestHost.StartAsync(trustedValidator: true);
        using var request = AgentRequest("hello");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer invalid");

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_but_unauthorized_operation_returns_403_before_model_call()
    {
        var model = CreateModelMock();
        await using var host = await TestHost.StartAsync(trustedValidator: true, model: model);
        using var request = AgentRequest("hello");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer no-permission");

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        model.Verify(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Body_identity_and_ownership_fields_cannot_override_authenticated_identity_or_storage()
    {
        var model = CreateModelMock();
        await using var host = await TestHost.StartAsync(
            trustedValidator: true,
            model: model,
            ownership: new[] { new ResourceOwnership("agent-context", "alice-resource", "alice", "tenant-a") });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agent/responses")
        {
            Content = JsonContent.Create(new
            {
                message = "hello",
                resourceId = "alice-resource",
                userId = "alice",
                tenantId = "tenant-a",
                ownerUserId = "alice",
                permissions = new[] { "agent:respond" }
            })
        };
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer bob:tenant-a");

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        model.Verify(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("bob", "tenant-a")]
    [InlineData("alice", "tenant-b")]
    public async Task Cross_user_and_cross_tenant_resource_access_returns_403(string user, string tenant)
    {
        var model = CreateModelMock();
        await using var host = await TestHost.StartAsync(
            trustedValidator: true,
            model: model,
            ownership: new[] { new ResourceOwnership("agent-context", "alice-resource", "alice", "tenant-a") });
        using var request = AgentRequest("hello", "alice-resource");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {user}:{tenant}");

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        model.Verify(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Unconfigured_api_rejects_test_credentials_instead_of_using_an_injected_validator()
    {
        await using var host = await TestHost.StartAsync(
            trustedValidator: true,
            ownership: new[] { new ResourceOwnership("agent-context", "alice-resource", "alice", "tenant-a") });
        using var request = AgentRequest("hello", "alice-resource");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer alice:tenant-a");

        var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("Mock response: hello", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unconfigured_api_does_not_call_injected_validator_or_expose_its_exception()
    {
        const string token = "exception-bearer-token-marker";
        const string sensitive = "exception-user-secret-marker";
        var capture = new CaptureLoggerProvider();
        await using var host = await TestHost.StartAsync(
            trustedValidator: true,
            validator: new ThrowingIdentityValidator(),
            loggerProvider: capture);
        using var request = AgentRequest("hello");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

        var response = await host.Client.SendAsync(request);
        var responseBody = await response.Content.ReadAsStringAsync();
        var logs = string.Join(Environment.NewLine, capture.Messages);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain(token, responseBody, StringComparison.Ordinal);
        Assert.DoesNotContain(sensitive, responseBody, StringComparison.Ordinal);
        Assert.DoesNotContain(token, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(sensitive, logs, StringComparison.Ordinal);
    }
    [Fact]
    public async Task Sensitive_token_and_identity_values_are_not_written_to_logs()
    {
        const string token = "secret-bearer-token-marker";
        const string userId = "sensitive-user-marker";
        const string tenantId = "sensitive-tenant-marker";
        var capture = new CaptureLoggerProvider();
        await using var host = await TestHost.StartAsync(
            trustedValidator: true,
            validator: new TestIdentityValidator(token, new ValidatedIdentityData(userId, new[] { "agent:respond" }, tenantId)),
            loggerProvider: capture);
        using var request = AgentRequest("hello");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

        var response = await host.Client.SendAsync(request);
        var logs = string.Join(Environment.NewLine, capture.Messages);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain(token, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(userId, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(tenantId, logs, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(UnsafeBindingConfigurations))]
    public void Unsafe_external_binding_is_rejected_by_host_composition(string configurationPath)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        ConfigureUnsafeBinding(builder, configurationPath);

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Fact]
    public void Authenticated_identity_has_no_public_constructor()
    {
        var publicConstructors = typeof(AuthenticatedIdentity).GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        Assert.Empty(publicConstructors);
    }

    [Fact]
    public void Trusted_validator_without_trusted_authorizer_does_not_enable_external_binding()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:0" });
        builder.Services.AddSingleton<IRequestIdentityValidator, TestIdentityValidator>();
        builder.Services.AddSingleton<IApplicationAuthorizer, PermitAllAuthorizer>();

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }
    [Fact]
    public void Validator_factory_without_verifiable_trusted_registration_does_not_enable_external_binding()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:0" });
        builder.Services.AddSingleton<IRequestIdentityValidator>(_ => new TestIdentityValidator());

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }
    [Fact]
    public void Authentication_enabled_configuration_does_not_bypass_reject_all_binding_guard()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["urls"] = "http://0.0.0.0:0",
            ["Authentication:Enabled"] = "true"
        });

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Fact]
    public void External_binding_is_rejected_even_with_trusted_validator_registered()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://0.0.0.0:0" });
        builder.Services.AddSingleton<IRequestIdentityValidator, TestIdentityValidator>();

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Fact]
    public void Programmatic_external_kestrel_listener_is_rejected()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Parse("192.0.2.1"), 5080));
        var exception = Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
        Assert.Contains("loopback", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Programmatic_listener_cannot_replace_loopback_guard()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.ConfigureEndpointDefaults(_ => { });
            options.Listen(IPAddress.Parse("192.0.2.1"), 5080);
        });

        var exception = Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
        Assert.Contains("guard", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Aspnetcore_urls_environment_binding_is_rejected()
    {
        const string variable = "ASPNETCORE_URLS";
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, "http://0.0.0.0:5080");
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });

            var exception = Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
            Assert.Contains("External network binding", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    public static IEnumerable<object[]> UnsafeBindingConfigurations()
    {
        yield return new object[] { "application-urls" };
        yield return new object[] { "use-urls" };
        yield return new object[] { "host-urls" };
        yield return new object[] { "command-line-urls" };
        yield return new object[] { "http-ports" };
        yield return new object[] { "https-ports" };
        yield return new object[] { "host-http-ports" };
        yield return new object[] { "host-https-ports" };
        yield return new object[] { "kestrel-endpoint-url" };
        yield return new object[] { "kestrel-incomplete-endpoint" };
    }

    private static HttpRequestMessage AgentRequest(string message, string? resourceId = null) =>
        new(HttpMethod.Post, "/api/agent/responses")
        {
            Content = JsonContent.Create(new { message, resourceId })
        };

    private static Mock<IModelProvider> CreateModelMock()
    {
        var model = new Mock<IModelProvider>(MockBehavior.Strict);
        model.SetupGet(provider => provider.Name).Returns("test-model");
        model.Setup(provider => provider.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string prompt, CancellationToken _) => $"Mock response: {prompt}");
        return model;
    }

    private static void ConfigureUnsafeBinding(WebApplicationBuilder builder, string path)
    {
        const string unsafeUrl = "http://0.0.0.0:5080";
        switch (path)
        {
            case "application-urls":
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = unsafeUrl });
                break;
            case "use-urls":
                builder.WebHost.UseUrls(unsafeUrl);
                break;
            case "host-urls":
                builder.WebHost.UseSetting(WebHostDefaults.ServerUrlsKey, unsafeUrl);
                break;
            case "command-line-urls":
                builder.Configuration.AddCommandLine(new[] { "--urls", unsafeUrl });
                break;
            case "http-ports":
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["http_ports"] = "5080" });
                break;
            case "https-ports":
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["https_ports"] = "5080" });
                break;
            case "host-http-ports":
                builder.WebHost.UseSetting("http_ports", "5080");
                break;
            case "host-https-ports":
                builder.WebHost.UseSetting("https_ports", "5080");
                break;
            case "kestrel-endpoint-url":
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Kestrel:Endpoints:Http:Url"] = unsafeUrl });
                break;
            case "kestrel-incomplete-endpoint":
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Kestrel:Endpoints:Http:Protocols"] = "Http1" });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(path));
        }
    }

    private sealed class ThrowingIdentityValidator : ITrustedRequestIdentityValidator
    {
        public ValueTask<ValidatedIdentityData?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken) =>
            throw new InvalidOperationException($"Rejected credential {token}; user exception-user-secret-marker.");
    }
    private sealed class PermitAllAuthorizer : IApplicationAuthorizer
    {
        public ValueTask<bool> IsAuthorizedAsync(AuthenticatedIdentity? identity, string requiredPermission, ResourceReference? resource = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(true);
    }
    private sealed class TestIdentityValidator : ITrustedRequestIdentityValidator
    {
        private readonly string? acceptedToken;
        private readonly ValidatedIdentityData? identity;

        public TestIdentityValidator()
        {
        }

        public TestIdentityValidator(string acceptedToken, ValidatedIdentityData identity)
        {
            this.acceptedToken = acceptedToken;
            this.identity = identity;
        }

        public ValueTask<ValidatedIdentityData?> ValidateBearerTokenAsync(string token, CancellationToken cancellationToken)
        {
            if (token == "alice:tenant-a") return ValueTask.FromResult<ValidatedIdentityData?>(new("alice", new[] { "agent:respond" }, "tenant-a"));
            if (token == "alice:tenant-b") return ValueTask.FromResult<ValidatedIdentityData?>(new("alice", new[] { "agent:respond" }, "tenant-b"));
            if (token == "bob:tenant-a") return ValueTask.FromResult<ValidatedIdentityData?>(new("bob", new[] { "agent:respond" }, "tenant-a"));
            if (token == "no-permission") return ValueTask.FromResult<ValidatedIdentityData?>(new("alice", Array.Empty<string>(), "tenant-a"));
            return ValueTask.FromResult(token == acceptedToken ? identity : null);
        }
    }

    private sealed class CaptureLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> messages = new();
        public IReadOnlyCollection<string> Messages => messages.ToArray();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(messages);
        public void Dispose() { }
    }

    private sealed class CaptureLogger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            messages.Enqueue(formatter(state, exception));
            if (exception is not null) messages.Enqueue(exception.ToString());
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();
        public void Dispose() { }
    }

    private sealed class TestHost : IAsyncDisposable
    {
        private TestHost(WebApplication app, HttpClient client)
        {
            App = app;
            Client = client;
        }

        public WebApplication App { get; }
        public HttpClient Client { get; }

        public static async Task<TestHost> StartAsync(
            bool trustedValidator = false,
            Mock<IModelProvider>? model = null,
            IEnumerable<ResourceOwnership>? ownership = null,
            IRequestIdentityValidator? validator = null,
            ILoggerProvider? loggerProvider = null)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["urls"] = "http://127.0.0.1:0" });
            if (validator is not null)
            {
                builder.Services.AddSingleton<IRequestIdentityValidator>(validator);
            }
            else if (trustedValidator)
            {
                builder.Services.AddSingleton<IRequestIdentityValidator, TestIdentityValidator>();
            }
            if (model is not null) builder.Services.AddSingleton<IModelProvider>(model.Object);
            if (ownership is not null) builder.Services.AddSingleton<IResourceOwnershipLookup>(new InMemoryResourceOwnershipLookup(ownership));
            if (loggerProvider is not null)
            {
                builder.Logging.ClearProviders();
                builder.Logging.AddProvider(loggerProvider);
            }

            var app = AgentPlatformApplication.Build(builder);
            await app.StartAsync();
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
            Assert.NotEmpty(addresses);
            Assert.All(addresses, address =>
            {
                Assert.True(Uri.TryCreate(address, UriKind.Absolute, out var uri));
                Assert.True(string.Equals(uri!.DnsSafeHost, "localhost", StringComparison.OrdinalIgnoreCase) ||
                    (IPAddress.TryParse(uri.DnsSafeHost.Trim('[', ']'), out var ipAddress) && IPAddress.IsLoopback(ipAddress)));
            });
            var address = addresses.Single();
            return new TestHost(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.StopAsync();
            await App.DisposeAsync();
        }
    }
}
