using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Authentication;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using AgentPlatform.Api;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.IdentityModel.Tokens.Jwt;
using Moq;
using Xunit;
using Server = Microsoft.AspNetCore.Hosting.Server.IServer;
using AddressFeature = Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature;

namespace AgentPlatform.Api.Tests.Security;

public sealed class OidcJwtAuthenticationIntegrationTests : IAsyncLifetime
{
    [Fact]
    public async Task Production_oidc_backchannel_requires_certificate_revocation_check()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["urls"] = "http://127.0.0.1:0",
            ["Authentication:Oidc:Issuer"] = "https://issuer.example",
            ["Authentication:Oidc:Audience"] = "agent-platform-api",
            ["Authentication:Oidc:SubjectClaimType"] = "sub",
            ["Authentication:Oidc:TenantClaimType"] = "tenant_id",
            ["Authentication:Oidc:PermissionClaimType"] = "permissions",
            ["Authentication:Oidc:PermissionMap:respond"] = "agent:respond"
        });

        await using var app = AgentPlatformApplication.Build(builder);
        var options = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var restrictedHandler = Assert.IsType<OidcOriginRestrictedHandler>(options.BackchannelHttpHandler);
        var httpHandler = Assert.IsType<HttpClientHandler>(restrictedHandler.InnerHandler);

        Assert.True(httpHandler.CheckCertificateRevocationList);
    }
    private SimulatedOidcIssuer _issuer = null!;
    private ApiTestHost _api = null!;
    private Mock<IModelProvider> _model = null!;

    public async Task InitializeAsync()
    {
        _issuer = await SimulatedOidcIssuer.StartAsync();
        _model = new Mock<IModelProvider>(MockBehavior.Strict);
        _model.SetupGet(provider => provider.Name).Returns("oidc-test-model");
        _model.Setup(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ModelCompletionRequest req, CancellationToken _) =>
                new ModelCompletionResult($"OIDC response: {req.UserMessage}", "oidc-test-model", "oidc-test-v1", "oidc-test-v1", 5, 5, 1));
        _api = await ApiTestHost.StartAsync(_issuer, _model.Object);
    }

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        await _issuer.DisposeAsync();
    }

    [Fact]
    public async Task Effective_bearer_options_are_explicit_and_exact()
    {
        var options = _api.App.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        Assert.Equal(_issuer.Issuer, options.Authority);
        Assert.Equal("agent-platform-api", options.Audience);
        Assert.False(options.MapInboundClaims);
        Assert.False(options.SaveToken);
        Assert.False(options.IncludeErrorDetails);
        Assert.True(options.RequireHttpsMetadata);
        Assert.True(options.RefreshOnIssuerKeyNotFound);
        Assert.Equal(TimeSpan.FromHours(12), options.AutomaticRefreshInterval);
        Assert.Equal(TimeSpan.FromMinutes(5), options.RefreshInterval);
        Assert.Equal(new[] { SecurityAlgorithms.RsaSha256 }, options.TokenValidationParameters.ValidAlgorithms);
        Assert.Equal(TimeSpan.FromSeconds(60), options.TokenValidationParameters.ClockSkew);
        Assert.True(options.TokenValidationParameters.ValidateIssuer);
        Assert.True(options.TokenValidationParameters.ValidateAudience);
        Assert.True(options.TokenValidationParameters.ValidateLifetime);
        Assert.True(options.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.True(options.TokenValidationParameters.RequireExpirationTime);
        Assert.True(options.TokenValidationParameters.RequireSignedTokens);
        Assert.False(options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience);
        Assert.False(options.TokenValidationParameters.IncludeTokenOnFailedValidation);
        Assert.False(options.TokenValidationParameters.LogTokenId);
        var discovery = await options.ConfigurationManager!.GetConfigurationAsync(CancellationToken.None);
        Assert.Equal(_issuer.Issuer, discovery.Issuer);
        Assert.NotEmpty(discovery.SigningKeys);

        ((IConfigurationRoot)_api.App.Configuration).Providers.Last()
            .Set("Authentication:Oidc:Issuer", "https://attacker.example.test");
        Assert.Equal(_issuer.Issuer, _api.App.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme).Authority);
    }

    [Fact]
    public void Permission_map_preserves_colon_delimited_external_claim_names()
    {
        var configuration = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Authentication:Oidc:Issuer"] = "https://issuer.example.test",
            ["Authentication:Oidc:Audience"] = "agent-platform-api",
            ["Authentication:Oidc:SubjectClaimType"] = "sub",
            ["Authentication:Oidc:TenantClaimType"] = "tenant_id",
            ["Authentication:Oidc:PermissionClaimType"] = "app_permissions",
            ["Authentication:Oidc:PermissionMap:agent:user"] = "agent:user",
            ["Authentication:Oidc:PermissionMap:agent:admin"] = "agent:admin",
            ["Authentication:Oidc:PermissionMap:agent:respond"] = "agent:respond"
        };

        var settings = OidcAuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(configuration)
            .Build())!;

        Assert.Equal(3, settings.PermissionMap.Count);
        Assert.Equal("agent:user", settings.PermissionMap["agent:user"]);
        Assert.Equal("agent:admin", settings.PermissionMap["agent:admin"]);
        Assert.Equal("agent:respond", settings.PermissionMap["agent:respond"]);
    }

    [Fact]
    public void Local_app_permissions_map_to_exact_user_and_admin_policy_claims()
    {
        const string issuer = "https://issuer.example.test";
        var configuration = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Authentication:Oidc:Issuer"] = issuer,
            ["Authentication:Oidc:Audience"] = "agent-platform-api",
            ["Authentication:Oidc:SubjectClaimType"] = "sub",
            ["Authentication:Oidc:TenantClaimType"] = "tenant_id",
            ["Authentication:Oidc:PermissionClaimType"] = "app_permissions",
            ["Authentication:Oidc:PermissionMap:agent:user"] = "agent:user",
            ["Authentication:Oidc:PermissionMap:agent:admin"] = "agent:admin",
            ["Authentication:Oidc:PermissionMap:agent:respond"] = "agent:respond"
        };
        var settings = OidcAuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(configuration)
            .Build())!;
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("sub", "local-admin-subject"),
            new Claim("tenant_id", "local"),
            new Claim("app_permissions", "agent:user"),
            new Claim("app_permissions", "agent:admin"),
            new Claim("app_permissions", "agent:respond")
        }, "Bearer");

        var mapped = new OidcPrincipalMapper(settings).Map(new ClaimsPrincipal(identity), issuer);

        Assert.NotNull(mapped);
        Assert.Equal(new[] { "agent:admin", "agent:respond", "agent:user" }, mapped.Permissions.Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "agent:admin", "agent:respond", "agent:user" }, identity
            .FindAll(OidcPrincipalMapper.ApplicationPermissionClaimType)
            .Select(claim => claim.Value)
            .Order(StringComparer.Ordinal));
        Assert.Equal("local", mapped.TenantId);
        Assert.Equal(issuer, mapped.Issuer);
        Assert.Equal("local-admin-subject", mapped.Subject);
    }

    [Fact]
    public void Mapper_rejects_an_issuer_outside_its_single_configured_profile()
    {
        var configuredIssuer = "https://configured-provider.example.test";
        var settings = OidcAuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(TestConfiguration(configuredIssuer, "http://127.0.0.1:0"))
            .Build())!;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", "same-subject"),
            new Claim("tenant_id", "tenant-a"),
            new Claim("permissions", "respond")
        }, "Bearer"));

        Assert.NotNull(new OidcPrincipalMapper(settings).Map(principal, configuredIssuer));
        Assert.Null(new OidcPrincipalMapper(settings).Map(principal, "https://unconfigured-provider.example.test"));
    }

    [Fact]
    public async Task Health_endpoints_are_anonymous_while_protected_api_endpoints_require_authentication()
    {
        using var missingUser = await _api.Client.GetAsync("/api/user");
        Assert.Equal(HttpStatusCode.Unauthorized, missingUser.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Client.PostAsJsonAsync("/api/agent/responses", new { message = "missing token" })).StatusCode);

        var rootHealth = await _api.Client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, rootHealth.StatusCode);
        var rootHealthBody = await rootHealth.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal(new[] { "status" }, rootHealthBody!.Keys);
        Assert.Equal("ok", rootHealthBody["status"]);

        var health = await _api.Client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var healthBody = await health.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal(new[] { "status" }, healthBody!.Keys);
        Assert.Equal("ok", healthBody["status"]);
    }

    [Fact]
    public async Task Authenticated_endpoint_accepts_any_valid_identity_and_rejects_missing_identity()
    {
        using var missing = await _api.Client.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/session");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "unmapped"));
        using var response = await _api.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task User_and_administrator_endpoints_require_their_explicit_permissions()
    {
        using var missingUser = await _api.Client.GetAsync("/api/user");
        using var missingAdmin = await _api.Client.GetAsync("/api/admin");
        Assert.Equal(HttpStatusCode.Unauthorized, missingUser.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missingAdmin.StatusCode);

        using var userRequest = new HttpRequestMessage(HttpMethod.Get, "/api/user");
        userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "user"));
        using var userResponse = await _api.Client.SendAsync(userRequest);
        Assert.Equal(HttpStatusCode.OK, userResponse.StatusCode);

        using var noUserPermissionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/user");
        noUserPermissionRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var noUserPermissionResponse = await _api.Client.SendAsync(noUserPermissionRequest);
        Assert.Equal(HttpStatusCode.Forbidden, noUserPermissionResponse.StatusCode);

        using var deniedAdminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin");
        deniedAdminRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "user"));
        using var deniedAdminResponse = await _api.Client.SendAsync(deniedAdminRequest);
        Assert.Equal(HttpStatusCode.Forbidden, deniedAdminResponse.StatusCode);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin");
        adminRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("admin-user", "tenant-a", "admin"));
        using var adminResponse = await _api.Client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
    }

    [Fact]
    public async Task Cors_allows_only_the_configured_loopback_frontend_origin()
    {
        using var allowed = new HttpRequestMessage(HttpMethod.Options, "/api/user");
        allowed.Headers.Add("Origin", "http://127.0.0.1:5173");
        allowed.Headers.Add("Access-Control-Request-Method", "GET");
        using var allowedResponse = await _api.Client.SendAsync(allowed);
        Assert.Equal("http://127.0.0.1:5173", allowedResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var denied = new HttpRequestMessage(HttpMethod.Options, "/api/user");
        denied.Headers.Add("Origin", "https://attacker.example.test");
        denied.Headers.Add("Access-Control-Request-Method", "GET");
        using var deniedResponse = await _api.Client.SendAsync(denied);
        Assert.False(deniedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Valid_token_succeeds_and_request_body_identity_fields_have_no_authority()
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agent/responses")
        {
            Content = JsonContent.Create(new
            {
                message = "hello",
                resourceId = "alice-resource",
                userId = "mallory",
                issuer = "https://attacker.example.test",
                subject = "mallory",
                tenantId = "tenant-b",
                permissions = new[] { "admin" },
                ownerUserId = "mallory"
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _api.Client.SendAsync(request);

        Assert.True(response.StatusCode == HttpStatusCode.OK, string.Join(Environment.NewLine, _api.Logs));
        Assert.Contains("OIDC response: hello", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        _model.Verify(provider => provider.GenerateAsync(It.Is<ModelCompletionRequest>(r => r.UserMessage == "hello"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("wrong-issuer")]
    [InlineData("wrong-audience")]
    [InlineData("wrong-audience-case")]
    [InlineData("wrong-audience-slash")]
    [InlineData("expired")]
    [InlineData("future-not-before")]
    [InlineData("missing-expiration")]
    [InlineData("unsupported-algorithm")]
    [InlineData("unsupported-symmetric")]
    [InlineData("unsigned")]
    [InlineData("malformed-payload")]
    [InlineData("invalid-signature")]
    public async Task Invalid_token_profiles_are_rejected(string scenario)
    {
        var token = _issuer.CreateToken(
            "alice",
            "tenant-a",
            "respond",
            scenario: scenario);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAgentAsync(token)).StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Optional_not_before_claim_may_be_absent_while_required_expiration_is_validated()
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond", scenario: "missing-not-before");

        using var response = await SendAgentAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.Is<ModelCompletionRequest>(r => r.UserMessage == "hello"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("conflicting-subject")]
    [InlineData("conflicting-tenant")]
    [InlineData("missing-subject")]
    [InlineData("empty-subject")]
    [InlineData("non-string-tenant")]
    public async Task Invalid_or_ambiguous_identity_claims_are_rejected(string scenario)
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond", scenario: scenario);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAgentAsync(token)).StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Identical_duplicate_singular_claims_are_accepted_by_explicit_policy()
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond", scenario: "identical-duplicates");

        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(token)).StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.Is<ModelCompletionRequest>(r => r.UserMessage == "hello"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Token_with_exact_api_audience_and_an_additional_audience_is_accepted()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(_issuer.CreateToken("alice", "tenant-a", "respond", scenario: "multiple-audiences"))).StatusCode);
    }

    [Fact]
    public void Synthetic_access_token_uses_five_minute_lifetime_within_accepted_target()
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond");
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var issuedAt = DateTime.SpecifyKind(parsed.Payload.IssuedAt, DateTimeKind.Utc);

        Assert.Equal(TimeSpan.FromMinutes(5), parsed.ValidTo - issuedAt);
    }

    [Theory]
    [InlineData("bob", "tenant-a")]
    [InlineData("alice", "tenant-b")]
    public async Task Authoritative_resource_lookup_denies_cross_user_and_cross_tenant_access(string subject, string tenant)
    {
        var token = _issuer.CreateToken(subject, tenant, "respond");
        using var response = await SendAgentAsync(token, "alice-resource");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Missing_tenant_fails_closed_for_tenant_scoped_resource()
    {
        using var response = await SendAgentAsync(_issuer.CreateToken("alice", string.Empty, "respond"), "alice-resource");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Token_and_sensitive_identity_values_are_absent_from_logs_and_failure_responses()
    {
        const string subject = "sensitive-subject-marker";
        const string tenant = "sensitive-tenant-marker";
        var token = _issuer.CreateToken(subject, tenant, "respond");
        using var response = await SendAgentAsync(token);
        var body = await response.Content.ReadAsStringAsync();
        var logs = string.Join(Environment.NewLine, _api.Logs);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(token, body, StringComparison.Ordinal);
        Assert.DoesNotContain(subject, body, StringComparison.Ordinal);
        Assert.DoesNotContain(tenant, body, StringComparison.Ordinal);
        Assert.DoesNotContain(token, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(subject, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(tenant, logs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Jwt_validation_failure_logs_and_response_do_not_expose_token_or_claim_values()
    {
        const string subject = "failed-sensitive-subject-marker";
        const string tenant = "failed-sensitive-tenant-marker";
        var token = _issuer.CreateToken(subject, tenant, "respond", scenario: "invalid-signature");
        using var response = await SendAgentAsync(token);
        var body = await response.Content.ReadAsStringAsync();
        var logs = string.Join(Environment.NewLine, _api.Logs);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var problem = JsonDocument.Parse(body);
        Assert.Equal("TOKEN_SIGNATURE_INVALID", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(response.Headers.GetValues("X-Correlation-ID").Single(), problem.RootElement.GetProperty("correlationId").GetString());
        Assert.DoesNotContain(token, body, StringComparison.Ordinal);
        Assert.DoesNotContain(subject, body, StringComparison.Ordinal);
        Assert.DoesNotContain(tenant, body, StringComparison.Ordinal);
        Assert.DoesNotContain(token, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(subject, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(tenant, logs, StringComparison.Ordinal);
    }

    [Fact]
    public void Stable_user_key_includes_issuer_and_subject_without_using_email()
    {
        var firstIssuer = "https://first-provider.example.test";
        var secondIssuer = "https://second-provider.example.test";
        var firstSettings = OidcAuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(TestConfiguration(firstIssuer, "http://127.0.0.1:0"))
            .Build())!;
        var secondSettings = OidcAuthenticationSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(TestConfiguration(secondIssuer, "http://127.0.0.1:0"))
            .Build())!;
        var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            new[]
            {
                new System.Security.Claims.Claim("sub", "shared-subject"),
                new System.Security.Claims.Claim("tenant_id", "tenant-a"),
                new System.Security.Claims.Claim("permissions", "respond"),
                new System.Security.Claims.Claim("email", "same@example.test")
            },
            "test"));

        var first = new OidcPrincipalMapper(firstSettings).Map(principal, firstIssuer)!;
        var second = new OidcPrincipalMapper(secondSettings).Map(principal, secondIssuer)!;

        Assert.NotEqual(first.UserId, second.UserId);
        Assert.Equal(firstIssuer, first.Issuer);
        Assert.Equal(secondIssuer, second.Issuer);
        Assert.Equal("shared-subject", first.Subject);
        Assert.Equal("shared-subject", second.Subject);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("wildcard")]
    [InlineData("role-only")]
    [InlineData("scope-only")]
    [InlineData("scp-only")]
    [InlineData("groups-only")]
    [InlineData("malformed")]
    public async Task Unknown_malformed_or_implicit_permission_sources_grant_no_access(string scenario)
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond", scenario: scenario);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAgentAsync(token)).StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Duplicate_identical_permission_values_are_deduplicated()
    {
        var token = _issuer.CreateToken("alice", "tenant-a", "respond", scenario: "duplicate-permission");

        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(token)).StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.Is<ModelCompletionRequest>(r => r.UserMessage == "hello"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Permission_array_maps_only_exact_allowlisted_values()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(_issuer.CreateToken("alice", "tenant-a", "respond", scenario: "permission-array"))).StatusCode);
    }

    [Fact]
    public async Task Multi_valued_user_and_admin_permissions_authorize_the_expected_endpoints()
    {
        var token = _issuer.CreateToken("local-admin", "local", "admin", scenario: "admin-permission-array");

        using var userRequest = new HttpRequestMessage(HttpMethod.Get, "/api/user");
        userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var userResponse = await _api.Client.SendAsync(userRequest);
        Assert.Equal(HttpStatusCode.OK, userResponse.StatusCode);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin");
        adminRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var adminResponse = await _api.Client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Key_rotation_refresh_and_known_key_removal_are_verified_per_test_instance()
    {
        var oldToken = _issuer.CreateToken("alice", "tenant-a", "respond");
        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(oldToken)).StatusCode);

        _issuer.AddSigningKey("issuer-key-2");
        var replacementToken = _issuer.CreateToken("alice", "tenant-a", "respond", keyId: "issuer-key-2");
        Assert.Equal(HttpStatusCode.OK, await PollStatusAsync(replacementToken, HttpStatusCode.OK));

        _issuer.RemoveSigningKey("issuer-key-1");
        // The current instance retains the standard metadata/JWKS cache until it refreshes.
        Assert.Equal(HttpStatusCode.OK, (await SendAgentAsync(oldToken)).StatusCode);

        await _api.DisposeAsync();
        _api = await ApiTestHost.StartAsync(_issuer, _model.Object);
        Assert.Equal(HttpStatusCode.Unauthorized, await PollStatusAsync(oldToken, HttpStatusCode.Unauthorized));
        Assert.Equal(HttpStatusCode.OK, await PollStatusAsync(replacementToken, HttpStatusCode.OK));
    }

    [Fact]
    public void Partial_oidc_configuration_fails_during_application_composition()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            var persistencePath = Path.Combine(Path.GetTempPath(), "agent-platform-api-tests", Guid.NewGuid().ToString("N"), "history.json");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Issuer"] = _issuer.Issuer
        });

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Theory]
    [InlineData("missing-audience")]
    [InlineData("http-issuer")]
    [InlineData("issuer-whitespace")]
    [InlineData("duplicate-claim-types")]
    [InlineData("unsupported-permission")]
    [InlineData("empty-permission-map")]
    public void Invalid_oidc_configuration_fails_closed_at_startup(string scenario)
    {
        var configuration = TestConfiguration(_issuer.Issuer, "http://127.0.0.1:5080");
        switch (scenario)
        {
            case "missing-audience":
                configuration.Remove("Authentication:Oidc:Audience");
                break;
            case "http-issuer":
                configuration["Authentication:Oidc:Issuer"] = "http://issuer.example.test";
                break;
            case "issuer-whitespace":
                configuration["Authentication:Oidc:Issuer"] = " https://issuer.example.test ";
                break;
            case "duplicate-claim-types":
                configuration["Authentication:Oidc:TenantClaimType"] = "sub";
                break;
            case "unsupported-permission":
                configuration["Authentication:Oidc:PermissionMap:respond"] = "admin:*";
                break;
            case "empty-permission-map":
                configuration.Remove("Authentication:Oidc:PermissionMap:respond");
                configuration.Remove("Authentication:Oidc:PermissionMap:user");
                configuration.Remove("Authentication:Oidc:PermissionMap:admin");
                break;
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
       builder.Configuration.AddInMemoryCollection(configuration);
        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Theory]
    [InlineData("wrong-metadata-issuer")]
    [InlineData("off-origin-jwks")]
    [InlineData("metadata-unavailable")]
    [InlineData("malformed-metadata")]
    [InlineData("malformed-jwks")]
    public async Task Discovery_metadata_must_match_configured_issuer_and_trusted_origin(string scenario)
    {
        if (scenario == "wrong-metadata-issuer") _issuer.SetMetadataIssuer("https://wrong-metadata.example.test");
        else if (scenario == "off-origin-jwks") _issuer.SetJwksUri(_issuer.OffOriginJwksUri);
        else if (scenario == "metadata-unavailable") _issuer.SetMetadataUnavailable();
        else if (scenario == "malformed-metadata") _issuer.SetMetadataMalformed();
        else _issuer.SetJwksMalformed();

        var response = await SendAgentAsync(_issuer.CreateToken("alice", "tenant-a", "respond"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Off_origin_backchannel_destination_is_rejected_before_network_send()
    {
        var recordingHandler = new RecordingHandler();
        using var invoker = new HttpMessageInvoker(new OidcOriginRestrictedHandler(_issuer.Issuer, recordingHandler));
        using var request = new HttpRequestMessage(HttpMethod.Get, _issuer.OffOriginJwksUri);

        await Assert.ThrowsAsync<HttpRequestException>(() => invoker.SendAsync(request, CancellationToken.None));
        Assert.Equal(0, recordingHandler.RequestCount);
    }

    [Fact]
    public void Loopback_policy_remains_enforced_with_complete_oidc_configuration()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            var persistencePath = Path.Combine(Path.GetTempPath(), "agent-platform-api-tests", Guid.NewGuid().ToString("N"), "history.json");
        builder.Configuration.AddInMemoryCollection(TestConfiguration(_issuer.Issuer, "http://0.0.0.0:5080"));

        Assert.Throws<InvalidOperationException>(() => AgentPlatformApplication.Build(builder));
    }

    [Fact]
    public void Endpoint_inventory_classifies_every_route_as_anonymous_or_protected()
    {
        var dataSources = _api.App.Services.GetRequiredService<IEnumerable<Microsoft.AspNetCore.Routing.EndpointDataSource>>();
        var endpoints = dataSources.SelectMany(source => source.Endpoints)
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .ToArray();
        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, endpoint =>
        {
            var anonymous = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null;
            var protectedEndpoint = endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>().Count > 0;
            Assert.True(anonymous ^ protectedEndpoint, $"Endpoint {endpoint.RoutePattern.RawText} must be classified exactly once.");
        });
    }

    [Fact]
    public async Task Permissionless_identity_is_authenticated_but_forbidden_before_model_invocation()
    {
        var response = await SendAgentAsync(_issuer.CreateToken("alice", "tenant-a", "unmapped"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _model.Verify(provider => provider.GenerateAsync(It.IsAny<ModelCompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Read_only_catalog_tool_is_protected_and_executes_only_with_agent_permission()
    {
        using var anonymous = await _api.Client.PostAsJsonAsync("/api/tools/invoke", new { toolId = "catalog.search", arguments = new { query = "schema" } });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var unauthorizedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/tools/invoke")
        {
            Content = JsonContent.Create(new { toolId = "catalog.search", arguments = new { query = "schema" } })
        };
        unauthorizedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "user"));
        using var forbidden = await _api.Client.SendAsync(unauthorizedRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var authorizedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/tools/invoke")
        {
            Content = JsonContent.Create(new { toolId = "catalog.search", arguments = new { query = "schema" } })
        };
        authorizedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var response = await _api.Client.SendAsync(authorizedRequest);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("platform.genui", body.RootElement.GetProperty("result").GetProperty("items")[0].GetProperty("id").GetString());
    }
    [Fact]
    public async Task Conversation_and_tool_outcome_are_owner_scoped_and_available_in_history()
    {
        var token = _issuer.CreateToken("local-admin", "tenant-a", "respond", scenario: "admin-permission-array");
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/conversations") { Content = JsonContent.Create(new { }) };
        create.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var created = await _api.Client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var conversationId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(conversationId));

        using var invoke = new HttpRequestMessage(HttpMethod.Post, "/api/tools/invoke")
        {
            Content = JsonContent.Create(new { toolId = "catalog.search", arguments = new { query = "schema" }, conversationId })
        };
        invoke.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var invoked = await _api.Client.SendAsync(invoke);
        Assert.Equal(HttpStatusCode.OK, invoked.StatusCode);

        using var history = new HttpRequestMessage(HttpMethod.Get, $"/api/conversations/{conversationId}");
        history.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var loaded = await _api.Client.SendAsync(history);
        Assert.Equal(HttpStatusCode.OK, loaded.StatusCode);
        var record = await loaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(record.GetProperty("toolExecutions").EnumerateArray(), item => item.GetProperty("toolId").GetString() == "catalog.search");

        using var otherOwner = new HttpRequestMessage(HttpMethod.Get, $"/api/conversations/{conversationId}");
        otherOwner.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "user"));
        using var denied = await _api.Client.SendAsync(otherOwner);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        using var crossOwnerTool = new HttpRequestMessage(HttpMethod.Post, "/api/tools/invoke")
        {
            Content = JsonContent.Create(new { toolId = "catalog.search", arguments = new { query = "schema" }, conversationId })
        };
        crossOwnerTool.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var crossOwnerToolResult = await _api.Client.SendAsync(crossOwnerTool);
        Assert.Equal(HttpStatusCode.NotFound, crossOwnerToolResult.StatusCode);
    }

    [Fact]
    public async Task Local_mcp_call_requires_explicit_same_tenant_admin_approval_and_is_single_use()
    {
        using var requester = new HttpRequestMessage(HttpMethod.Post, "/api/mcp/approvals")
        {
            Content = JsonContent.Create(new { toolId = "catalog.search", arguments = new { query = "core" } })
        };
        requester.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var requestResponse = await _api.Client.SendAsync(requester);
        Assert.Equal(HttpStatusCode.OK, requestResponse.StatusCode);
        var requestBody = await requestResponse.Content.ReadFromJsonAsync<JsonElement>();
        var approvalId = requestBody.GetProperty("approvalId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(approvalId));

        using var beforeApproval = new HttpRequestMessage(HttpMethod.Post, "/api/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { approvalId } })
        };
        beforeApproval.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var denied = await _api.Client.SendAsync(beforeApproval);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);

        using var queueRequest = new HttpRequestMessage(HttpMethod.Get, "/api/mcp/approvals");
        queueRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("admin", "tenant-a", "admin"));
        using var queueResponse = await _api.Client.SendAsync(queueRequest);
        Assert.Equal(HttpStatusCode.OK, queueResponse.StatusCode);
        var queued = await queueResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.Contains(queued ?? Array.Empty<JsonElement>(), item => item.GetProperty("approvalId").GetString() == approvalId && item.GetProperty("requesterLabel").GetString()!.Contains("alice", StringComparison.Ordinal));

        using var approve = new HttpRequestMessage(HttpMethod.Post, $"/api/mcp/approvals/{approvalId}/approve");
        approve.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("admin", "tenant-a", "admin", "respond"));
        using var approved = await _api.Client.SendAsync(approve);
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);

        using var requesterStatus = new HttpRequestMessage(HttpMethod.Get, $"/api/mcp/approvals/{approvalId}");
        requesterStatus.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var pendingQueue = await _api.Client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/api/mcp/approvals")
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("admin", "tenant-a", "respond", scenario: "admin-permission-array")) }
        });
        Assert.Equal(HttpStatusCode.OK, pendingQueue.StatusCode);
        Assert.Empty(await pendingQueue.Content.ReadFromJsonAsync<JsonElement[]>() ?? Array.Empty<JsonElement>());
        using var statusResponse = await _api.Client.SendAsync(requesterStatus);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        Assert.Equal("approved", (await statusResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        using var wrongRequesterStatus = new HttpRequestMessage(HttpMethod.Get, $"/api/mcp/approvals/{approvalId}");
        wrongRequesterStatus.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("mallory", "tenant-a", "respond"));
        using var wrongStatusResponse = await _api.Client.SendAsync(wrongRequesterStatus);
        Assert.Equal(HttpStatusCode.Forbidden, wrongStatusResponse.StatusCode);

        using var call = new HttpRequestMessage(HttpMethod.Post, "/api/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 2, method = "tools/call", @params = new { approvalId } })
        };
        call.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var result = await _api.Client.SendAsync(call);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var resultJson = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
        var toolOutputText = resultJson.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        Assert.NotNull(toolOutputText);
        using var toolOutput = JsonDocument.Parse(toolOutputText!);
        Assert.Equal("platform.core", toolOutput.RootElement.GetProperty("items")[0].GetProperty("id").GetString());

        using var replay = new HttpRequestMessage(HttpMethod.Post, "/api/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 3, method = "tools/call", @params = new { approvalId } })
        };
        replay.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.CreateToken("alice", "tenant-a", "respond"));
        using var replayResponse = await _api.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Conflict, replayResponse.StatusCode);
    }
    private Task<HttpResponseMessage> SendAgentAsync(string token, string? resourceId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/agent/responses")
        {
            Content = JsonContent.Create(new { message = "hello", resourceId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _api.Client.SendAsync(request);
    }

    private async Task<HttpStatusCode> PollStatusAsync(string token, HttpStatusCode expected)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            using var response = await SendAgentAsync(token);
            if (response.StatusCode == expected) return response.StatusCode;
            await Task.Delay(100);
        }

        return HttpStatusCode.NotFound;
    }

    private static Dictionary<string, string?> TestConfiguration(string issuer, string url) => new(StringComparer.Ordinal)
    {
        ["urls"] = url,
        ["Authentication:Oidc:Issuer"] = issuer,
        ["Authentication:Oidc:Audience"] = "agent-platform-api",
        ["Authentication:Oidc:SubjectClaimType"] = "sub",
        ["Authentication:Oidc:TenantClaimType"] = "tenant_id",
        ["Authentication:Oidc:PermissionClaimType"] = "permissions",
        ["Authentication:Oidc:PermissionMap:respond"] = "agent:respond",
        ["Authentication:Oidc:PermissionMap:user"] = "agent:user",
        ["Authentication:Oidc:PermissionMap:admin"] = "agent:admin"
    };

    private sealed class ApiTestHost(WebApplication app, HttpClient client, CaptureLoggerProvider capture, string persistencePath) : IAsyncDisposable
    {
        public WebApplication App { get; } = app;
        public HttpClient Client { get; } = client;
        public IReadOnlyCollection<string> Logs => capture.Messages;

        public static async Task<ApiTestHost> StartAsync(SimulatedOidcIssuer issuer, IModelProvider model)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            var persistencePath = Path.Combine(Path.GetTempPath(), "agent-platform-api-tests", Guid.NewGuid().ToString("N"), "history.json");
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["urls"] = "http://127.0.0.1:0",
                ["Authentication:Oidc:Issuer"] = issuer.Issuer,
                ["Authentication:Oidc:Audience"] = "agent-platform-api",
                ["Authentication:Oidc:SubjectClaimType"] = "sub",
                ["Authentication:Oidc:TenantClaimType"] = "tenant_id",
                ["Authentication:Oidc:PermissionClaimType"] = "permissions",
                ["Authentication:Oidc:PermissionMap:respond"] = "agent:respond",
                ["Authentication:Oidc:PermissionMap:user"] = "agent:user",
                ["Authentication:Oidc:PermissionMap:admin"] = "agent:admin",
                ["Persistence:FilePath"] = persistencePath
            });
            builder.Services.AddSingleton(model);
            var aliceIdentityKey = $"{issuer.Issuer.Length}:{issuer.Issuer}5:alice";
            builder.Services.AddSingleton<IResourceOwnershipLookup>(new InMemoryResourceOwnershipLookup(new[]
            {
                new ResourceOwnership("agent-context", "alice-resource", aliceIdentityKey, "tenant-a")
            }));
            var expectedThumbprint = issuer.Certificate.Thumbprint;
            var capture = new CaptureLoggerProvider();
            builder.Logging.AddProvider(capture);
            builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // Trust only this ephemeral fixture certificate, only in this test host.
                options.BackchannelHttpHandler = new OidcOriginRestrictedHandler(issuer.Issuer, new HttpClientHandler
                {
                    UseProxy = false,
                    SslProtocols = SslProtocols.Tls12,
                    ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                        certificate is not null && string.Equals(certificate.Thumbprint, expectedThumbprint, StringComparison.OrdinalIgnoreCase)
                });
            });

            var app = AgentPlatformApplication.Build(builder);
            await app.StartAsync();
            var address = app.Services.GetRequiredService<Server>().Features.Get<AddressFeature>()!.Addresses.Single();
            return new ApiTestHost(app, new HttpClient { BaseAddress = new Uri(address) }, capture, persistencePath);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.StopAsync();
            await App.DisposeAsync();
            var persistenceDirectory = Path.GetDirectoryName(persistencePath)!;
            if (Directory.Exists(persistenceDirectory)) Directory.Delete(persistenceDirectory, true);
        }
    }

    private sealed class CaptureLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _messages = new();
        public IReadOnlyCollection<string> Messages => _messages.ToArray();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(_messages);
        public void Dispose() { }
    }

    private sealed class CaptureLogger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            messages.Enqueue(formatter(state, exception));
            if (exception is not null) messages.Enqueue(exception.ToString());
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class SimulatedOidcIssuer(WebApplication app, X509Certificate2 certificate, string issuer) : IAsyncDisposable
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, RSA> _keys = new(StringComparer.Ordinal);

        public string Issuer { get; private set; } = issuer;
        public string OffOriginJwksUri { get; private set; } = string.Empty;
        public X509Certificate2 Certificate { get; } = certificate;
        private string? _metadataIssuer;
        private string? _jwksUri;
        private bool _metadataUnavailable;
        private bool _metadataMalformed;
        private bool _jwksMalformed;

        public void SetMetadataIssuer(string issuer) => _metadataIssuer = issuer;
        public void SetJwksUri(string jwksUri) => _jwksUri = jwksUri;
        public void SetMetadataUnavailable() => _metadataUnavailable = true;
        public void SetMetadataMalformed() => _metadataMalformed = true;
        public void SetJwksMalformed() => _jwksMalformed = true;

        public void AddSigningKey(string keyId)
        {
            lock (_gate) _keys.Add(keyId, RSA.Create(2048));
        }

        public void RemoveSigningKey(string keyId)
        {
            lock (_gate)
            {
                if (_keys.Remove(keyId, out var key)) key.Dispose();
            }
        }

        public static async Task<SimulatedOidcIssuer> StartAsync()
        {
            var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName("localhost");
            san.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(san.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                false));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                new OidCollection { new("1.3.6.1.5.5.7.3.1") },
                false));
            using var generatedCertificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(2));
            const string certificatePassword = "test-only-pfx-password";
            var certificate = X509CertificateLoader.LoadPkcs12(
                generatedCertificate.Export(X509ContentType.Pkcs12, certificatePassword),
                certificatePassword,
                X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.Exportable);
            if (!certificate.HasPrivateKey) throw new InvalidOperationException("The simulated issuer certificate has no private key.");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            var persistencePath = Path.Combine(Path.GetTempPath(), "agent-platform-api-tests", Guid.NewGuid().ToString("N"), "history.json");
            var issuerLogs = new CaptureLoggerProvider();
            builder.Logging.AddProvider(issuerLogs);
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
            builder.WebHost.ConfigureKestrel(options =>
            {
                Action<Microsoft.AspNetCore.Server.Kestrel.Core.ListenOptions> configureHttps = listen =>
                {
                    listen.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
                    listen.UseHttps(https =>
                    {
                        https.ServerCertificate = certificate;
                        https.SslProtocols = SslProtocols.Tls12;
                    });
                };
                options.Listen(IPAddress.Loopback, 0, configureHttps);
                options.Listen(IPAddress.Loopback, 0, configureHttps);
            });
            var app = builder.Build();
            var state = new SimulatedOidcIssuer(app, certificate, string.Empty);
            state._keys.Add("issuer-key-1", key);
            app.MapGet("/.well-known/openid-configuration", (HttpContext context) =>
            {
                if (state._metadataUnavailable) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                if (state._metadataMalformed) return Results.Text("{ malformed metadata");
                var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}";
                var metadata = new
                {
                    issuer = state._metadataIssuer ?? baseUrl,
                    jwks_uri = state._jwksUri ?? $"{baseUrl}/jwks",
                    response_types_supported = new[] { "code" },
                    subject_types_supported = new[] { "public" },
                    id_token_signing_alg_values_supported = new[] { "RS256" }
                };
                return Results.Json(metadata);
            });
            app.MapGet("/jwks", () => state._jwksMalformed ? Results.Text("{ malformed keys") : Results.Json(state.CreateJwks()));
            await app.StartAsync();
            var addresses = app.Services.GetRequiredService<Server>().Features.Get<AddressFeature>()!.Addresses.ToArray();
            state.Issuer = addresses[0].TrimEnd('/');
            state.OffOriginJwksUri = $"{addresses[1].TrimEnd('/')}/jwks";
            using var probeHandler = new HttpClientHandler
            {
                UseProxy = false,
                SslProtocols = SslProtocols.Tls12,
                ServerCertificateCustomValidationCallback = (_, serverCertificate, _, _) =>
                    serverCertificate is not null && string.Equals(serverCertificate.Thumbprint, certificate.Thumbprint, StringComparison.OrdinalIgnoreCase)
            };
            using var probeClient = new HttpClient(probeHandler);
            HttpResponseMessage probeResponse;
            try
            {
                probeResponse = await probeClient.GetAsync($"{state.Issuer}/.well-known/openid-configuration");
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Could not reach simulated HTTPS issuer at {state.Issuer}, cert private key={certificate.HasPrivateKey}. Logs: {string.Join(Environment.NewLine, issuerLogs.Messages)}",
                    exception);
            }
            using (probeResponse)
            {
            probeResponse.EnsureSuccessStatusCode();
            }
            return state;
        }

        public string CreateToken(string subject, string tenant, string permission, string scenario = "valid", string keyId = "issuer-key-1")
        {
            var issuer = Issuer;
            var audience = "agent-platform-api";
            var expires = DateTimeOffset.UtcNow.AddMinutes(5);
            var notBefore = DateTimeOffset.UtcNow.AddSeconds(-5);
            var issuedAt = DateTimeOffset.UtcNow;
            var claims = new List<string>();
            if (scenario != "missing-subject") claims.Add($"\"sub\":\"{(scenario == "empty-subject" ? string.Empty : subject)}\"");
            if (scenario == "conflicting-subject") claims.Add("\"sub\":\"mallory\"");
            if (scenario == "identical-duplicates") claims.Add($"\"sub\":\"{subject}\"");

            if (scenario == "non-string-tenant") claims.Add("\"tenant_id\":42");
            else if (!string.IsNullOrEmpty(tenant)) claims.Add($"\"tenant_id\":\"{tenant}\"");
            if (scenario == "conflicting-tenant") claims.Add("\"tenant_id\":\"tenant-b\"");
            if (scenario == "identical-duplicates") claims.Add($"\"tenant_id\":\"{tenant}\"");

            if (scenario == "duplicate-permission")
                claims.AddRange(new[] { "\"permissions\":\"respond\"", "\"permissions\":\"respond\"" });
            else if (scenario == "permission-array") claims.Add("\"permissions\":[\"unknown\",\"respond\",\"respond\"]");
            else if (scenario == "admin-permission-array") claims.Add("\"permissions\":[\"user\",\"admin\",\"respond\"]");
            else if (scenario == "role-only") claims.Add("\"roles\":[\"agent:respond\"]");
            else if (scenario == "scope-only") claims.Add("\"scope\":\"agent:respond\"");
            else if (scenario == "scp-only") claims.Add("\"scp\":\"agent:respond\"");
            else if (scenario == "groups-only") claims.Add("\"groups\":[\"agent:respond\"]");
            else if (scenario == "wildcard") claims.Add("\"permissions\":\"*\"");
            else if (scenario == "malformed") claims.Add("\"permissions\":42");
            else claims.Add($"\"permissions\":\"{(scenario == "unknown" ? "unknown" : permission)}\"");

            if (scenario == "expired") expires = DateTimeOffset.UtcNow.AddMinutes(-5);
            if (scenario == "future-not-before") notBefore = DateTimeOffset.UtcNow.AddMinutes(5);
            var tokenIssuer = scenario == "wrong-issuer" ? "https://other.example.test" : issuer;
            var tokenAudience = scenario switch
            {
                "wrong-audience" => "other-api",
                "wrong-audience-case" => "Agent-Platform-Api",
                "wrong-audience-slash" => "agent-platform-api/",
                _ => audience
            };
            var audienceJson = scenario == "multiple-audiences"
                ? "[\"agent-platform-api\",\"additional-api\"]"
                : $"\"{tokenAudience}\"";
            var algorithm = scenario switch
            {
                "unsupported-algorithm" => SecurityAlgorithms.RsaSha384,
                "unsupported-symmetric" => SecurityAlgorithms.HmacSha256,
                "unsigned" => SecurityAlgorithms.None,
                _ => SecurityAlgorithms.RsaSha256
            };
            var kid = keyId;
            var header = Base64UrlEncoder.Encode($"{{\"alg\":\"{algorithm}\",\"typ\":\"JWT\",\"kid\":\"{kid}\"}}");
            var rawClaims = string.Join(',', claims);
            var notBeforeJson = scenario == "missing-not-before" ? string.Empty : $"\"nbf\":{notBefore.ToUnixTimeSeconds()},";
            var issuedAtJson = $"\"iat\":{issuedAt.ToUnixTimeSeconds()},";
            var expirationJson = scenario == "missing-expiration" ? string.Empty : $"\"exp\":{expires.ToUnixTimeSeconds()},";
            var payload = scenario == "malformed-payload"
                ? $"{{\"iss\":\"{tokenIssuer}\",\"aud\":{audienceJson},{expirationJson}{issuedAtJson}{rawClaims},"
                : $"{{\"iss\":\"{tokenIssuer}\",\"aud\":{audienceJson},{expirationJson}{issuedAtJson}{notBeforeJson}{rawClaims}}}";
            var encodedPayload = Base64UrlEncoder.Encode(payload);
            var signingInput = $"{header}.{encodedPayload}";
            byte[] signature;
            lock (_gate)
            {
                signature = _keys[kid].SignData(
                    Encoding.ASCII.GetBytes(signingInput),
                    algorithm == SecurityAlgorithms.RsaSha384 ? HashAlgorithmName.SHA384 : HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);
            }
            if (scenario == "invalid-signature") signature = RandomNumberGenerator.GetBytes(256);
            if (scenario == "unsigned") return $"{signingInput}.";
            return $"{signingInput}.{Base64UrlEncoder.Encode(signature)}";
        }

        private object CreateJwks()
        {
            lock (_gate)
            {
                return new
                {
                    keys = _keys.Select(pair =>
                    {
                        var parameters = pair.Value.ExportParameters(false);
                        return new { kty = "RSA", use = "sig", kid = pair.Key, alg = "RS256", n = Base64UrlEncoder.Encode(parameters.Modulus!), e = Base64UrlEncoder.Encode(parameters.Exponent!) };
                    }).ToArray()
                };
            }
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var key in _keys.Values.Distinct()) key.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
            Certificate.Dispose();
        }
    }
}
