using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using Xunit;

namespace AgentPlatform.Api.Tests.Security;

public sealed class IdentityModelClaimBehaviorTests
{
    [Fact]
    public async Task Json_web_token_handler_collapses_identical_duplicate_claims_to_one_value()
    {
        const string issuer = "https://issuer.example.test";
        const string audience = "agent-platform-api";
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "test-key" };
        var now = DateTime.UtcNow;
        var token = CreateRawToken(rsa, issuer, audience, now,
            "\"sub\":\"alice\",\"sub\":\"alice\",\"tenant_id\":\"tenant-a\",\"tenant_id\":\"tenant-a\",\"permissions\":\"agent:respond\",\"permissions\":\"agent:respond\",\"permissions\":\"unknown:permission\"");
        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ClockSkew = TimeSpan.FromSeconds(60),
            NameClaimType = "sub",
            RoleClaimType = "role"
        });

        Assert.True(result.IsValid, result.Exception?.ToString());
        var identity = Assert.IsAssignableFrom<ClaimsIdentity>(result.ClaimsIdentity);
        Assert.Equal(new[] { "alice" }, identity.FindAll("sub").Select(claim => claim.Value));
        Assert.Equal(new[] { "tenant-a" }, identity.FindAll("tenant_id").Select(claim => claim.Value));
        Assert.Equal(new[] { "unknown:permission" }, identity.FindAll("permissions").Select(claim => claim.Value));
    }

    [Fact]
    public async Task Json_web_token_handler_collapses_conflicting_duplicate_singular_claims_to_last_value()
    {
        const string issuer = "https://issuer.example.test";
        const string audience = "agent-platform-api";
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "test-key" };
        var now = DateTime.UtcNow;
        var token = CreateRawToken(rsa, issuer, audience, now,
            "\"sub\":\"alice\",\"sub\":\"mallory\",\"tenant_id\":\"tenant-a\",\"tenant_id\":\"tenant-b\"");
        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            ClockSkew = TimeSpan.FromSeconds(60)
        });

        Assert.True(result.IsValid, result.Exception?.ToString());
        var identity = Assert.IsAssignableFrom<ClaimsIdentity>(result.ClaimsIdentity);
        Assert.Equal(new[] { "mallory" }, identity.FindAll("sub").Select(claim => claim.Value));
        Assert.Equal(new[] { "tenant-b" }, identity.FindAll("tenant_id").Select(claim => claim.Value));
    }

    [Fact]
    public void Jwt_security_token_handler_also_collapses_conflicting_duplicate_singular_claims_to_last_value()
    {
        const string issuer = "https://issuer.example.test";
        const string audience = "agent-platform-api";
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "test-key" };
        var now = DateTime.UtcNow;
        var token = CreateRawToken(rsa, issuer, audience, now,
            "\"sub\":\"alice\",\"sub\":\"mallory\",\"tenant_id\":\"tenant-a\",\"tenant_id\":\"tenant-b\"");
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            ClockSkew = TimeSpan.FromSeconds(60)
        };

        var standardHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = standardHandler.ValidateToken(token, parameters, out _);
        var identity = Assert.IsAssignableFrom<ClaimsIdentity>(principal.Identity);
        Assert.Equal(new[] { "mallory" }, identity.FindAll("sub").Select(claim => claim.Value));
        Assert.Equal(new[] { "tenant-b" }, identity.FindAll("tenant_id").Select(claim => claim.Value));
    }

    private static string CreateRawToken(RSA rsa, string issuer, string audience, DateTime now, string duplicateClaims)
    {
        var header = Base64UrlEncoder.Encode("{\"alg\":\"RS256\",\"typ\":\"JWT\",\"kid\":\"test-key\"}");
        var payloadJson = $"{{\"iss\":\"{issuer}\",\"aud\":\"{audience}\",\"nbf\":{new DateTimeOffset(now.AddSeconds(-5)).ToUnixTimeSeconds()},\"exp\":{new DateTimeOffset(now.AddMinutes(5)).ToUnixTimeSeconds()},{duplicateClaims}}}";
        var payload = Base64UrlEncoder.Encode(payloadJson);
        var signingInput = $"{header}.{payload}";
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Base64UrlEncoder.Encode(signature)}";
    }
}
