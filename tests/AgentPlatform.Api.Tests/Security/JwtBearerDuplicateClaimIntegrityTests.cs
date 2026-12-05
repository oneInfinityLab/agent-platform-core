using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using AgentPlatform.Api.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace AgentPlatform.Api.Tests.Security;

public sealed class JwtBearerDuplicateClaimIntegrityTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "agent-platform-api";
    private readonly RSA _rsa = RSA.Create(2048);
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private int _applicationIdentityMappings;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
            ApplicationName = typeof(JwtBearerDuplicateClaimIntegrityTests).Assembly.FullName
        });
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        var signingKey = new RsaSecurityKey(_rsa) { KeyId = "gate-b-key" };
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = false;
                options.RequireHttpsMetadata = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = Issuer,
                    ValidateAudience = true,
                    ValidAudience = Audience,
                    IgnoreTrailingSlashWhenValidatingAudience = false,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
                    ClockSkew = TimeSpan.FromSeconds(60)
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (!JwtPayloadClaimIntegrity.IsValid(context.SecurityToken, "sub", "tenant_id"))
                        {
                            context.Fail("Token claim integrity check failed.");
                        }

                        return Task.CompletedTask;
                    }
                };
            });
        builder.Services.AddAuthorization(options =>
        {
            options.FallbackPolicy = options.DefaultPolicy;
        });

        _app = builder.Build();
        _app.UseAuthentication();
        _app.Use(async (context, next) =>
        {
            // This represents the later application identity mapper. It must never see a principal
            // for a token rejected by the post-validation integrity event.
            if (context.User.Identity?.IsAuthenticated == true)
            {
                Interlocked.Increment(ref _applicationIdentityMappings);
            }

            await next(context);
        });
        _app.UseAuthorization();
        _app.MapGet("/protected", () => Results.Ok("authenticated"));
        await _app.StartAsync();
        var address = _app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!
            .Addresses.Single();
        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        _rsa.Dispose();
    }

    [Fact]
    public async Task Single_subject_is_accepted_and_application_mapping_occurs()
    {
        var response = await SendAsync(CreateToken("\"sub\":\"alice\""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, _applicationIdentityMappings);
    }

    [Fact]
    public async Task Identical_duplicate_subject_and_tenant_are_accepted()
    {
        var response = await SendAsync(CreateToken("\"sub\":\"alice\",\"sub\":\"alice\",\"tenant_id\":\"t1\",\"tenant_id\":\"t1\""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, _applicationIdentityMappings);
    }

    [Theory]
    [InlineData("\"sub\":\"alice\",\"sub\":\"mallory\"")]
    [InlineData("\"tenant_id\":\"t1\",\"tenant_id\":\"t2\"")]
    [InlineData("\"sub\":\"alice\",\"\\u0073ub\":\"mallory\"")]
    [InlineData("\"sub\":\"alice\",\"tenant_id\":42")]
    [InlineData("\"sub\":\"alice\",\"tenant_id\":null")]
    public async Task Conflicting_escaped_or_non_string_singular_claims_are_rejected(string claims)
    {
        var response = await SendAsync(CreateToken(claims));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, _applicationIdentityMappings);
    }

    [Fact]
    public async Task Nested_and_array_properties_are_not_treated_as_top_level_claims()
    {
        var response = await SendAsync(CreateToken("\"sub\":\"alice\",\"profile\":{\"sub\":\"mallory\"},\"items\":[{\"tenant_id\":\"other\"},1]"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, _applicationIdentityMappings);
    }

    [Fact]
    public async Task Malformed_payload_is_rejected_before_application_mapping()
    {
        var response = await SendAsync(CreateToken("\"sub\":\"alice\"", malformedPayload: true));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, _applicationIdentityMappings);
    }

    [Fact]
    public async Task Invalid_signature_is_rejected()
    {
        var token = CreateToken("\"sub\":\"alice\"");
        var parts = token.Split('.');
        parts[2] = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(256));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(string.Join('.', parts))).StatusCode);
    }

    [Fact]
    public async Task Wrong_issuer_and_audience_are_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(CreateToken("\"sub\":\"alice\"", issuer: "https://other.example.test"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(CreateToken("\"sub\":\"alice\"", audience: "other-api"))).StatusCode);
    }

    [Fact]
    public async Task Expired_and_unsupported_algorithm_tokens_are_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(CreateToken("\"sub\":\"alice\"", expiresIn: TimeSpan.FromMinutes(-5)))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(CreateToken("\"sub\":\"alice\"", algorithm: SecurityAlgorithms.RsaSha384))).StatusCode);
    }

    [Fact]
    public void Missing_payload_and_unsupported_security_token_types_fail_closed()
    {
        Assert.False(JwtPayloadClaimIntegrity.IsPayloadValid(null, "sub", "tenant_id"));
        Assert.False(JwtPayloadClaimIntegrity.IsValid(new UnsupportedSecurityToken(), "sub", "tenant_id"));
    }

    private async Task<HttpResponseMessage> SendAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/protected");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request);
    }

    private string CreateToken(
        string claims,
        string issuer = Issuer,
        string audience = Audience,
        TimeSpan? expiresIn = null,
        string algorithm = SecurityAlgorithms.RsaSha256,
        bool malformedPayload = false)
    {
        var now = DateTimeOffset.UtcNow;
        var header = Base64UrlEncoder.Encode($"{{\"alg\":\"{algorithm}\",\"typ\":\"JWT\",\"kid\":\"gate-b-key\"}}");
        var json = malformedPayload
            ? "{\"iss\":\"" + issuer + "\",\"aud\":\"" + audience + "\",\"exp\":" + now.AddMinutes(5).ToUnixTimeSeconds() + ",\"nbf\":" + now.AddSeconds(-5).ToUnixTimeSeconds() + ",\"sub\":\"alice\","
            : $"{{\"iss\":\"{issuer}\",\"aud\":\"{audience}\",\"exp\":{now.Add(expiresIn ?? TimeSpan.FromMinutes(5)).ToUnixTimeSeconds()},\"nbf\":{now.AddSeconds(-5).ToUnixTimeSeconds()},{claims}}}";
        var payload = Base64UrlEncoder.Encode(json);
        var signingInput = $"{header}.{payload}";
        var padding = algorithm == SecurityAlgorithms.RsaSha384 ? HashAlgorithmName.SHA384 : HashAlgorithmName.SHA256;
        var signature = _rsa.SignData(Encoding.ASCII.GetBytes(signingInput), padding, RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Base64UrlEncoder.Encode(signature)}";
    }

    private sealed class UnsupportedSecurityToken : SecurityToken
    {
        public override string Id => "unsupported";
        public override string Issuer => "issuer";
        public override SecurityKey SigningKey { get; set; } = null!;
        public override SecurityKey SecurityKey => null!;
        public override DateTime ValidFrom => DateTime.MinValue;
        public override DateTime ValidTo => DateTime.MaxValue;
    }
}
