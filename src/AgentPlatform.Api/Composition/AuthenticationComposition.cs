using AgentPlatform.Api.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace AgentPlatform.Api.Composition;

internal static class AuthenticationComposition
{
    public static OidcAuthenticationSettings? AddPlatformAuthenticationAndAuthorization(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var oidcSettings = OidcAuthenticationSettings.Read(configuration);
        var authenticationScheme = oidcSettings is null
            ? RejectAllAuthenticationHandler.SchemeName
            : JwtBearerDefaults.AuthenticationScheme;

        var authentication = services.AddAuthentication(options =>
        {
            options.DefaultScheme = authenticationScheme;
            options.DefaultAuthenticateScheme = authenticationScheme;
            options.DefaultChallengeScheme = authenticationScheme;
            options.DefaultForbidScheme = authenticationScheme;
        });

        if (oidcSettings is null)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, RejectAllAuthenticationHandler>(
                RejectAllAuthenticationHandler.SchemeName,
                _ => { });
        }
        else
        {
            services.AddSingleton(oidcSettings);
            services.AddSingleton<OidcPrincipalMapper>();
            authentication.AddJwtBearer(options =>
            {
                options.Authority = oidcSettings.Issuer;
                options.Audience = oidcSettings.Audience;
                options.RequireHttpsMetadata = true;
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = false;
                options.RefreshOnIssuerKeyNotFound = true;
                options.AutomaticRefreshInterval = TimeSpan.FromHours(12);
                options.RefreshInterval = TimeSpan.FromMinutes(5);
                options.BackchannelHttpHandler ??= new OidcOriginRestrictedHandler(
                    oidcSettings.Issuer,
                    new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true });
                options.TokenValidationParameters = new()
                {
                    ValidateIssuer = true,
                    ValidIssuer = oidcSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = oidcSettings.Audience,
                    IgnoreTrailingSlashWhenValidatingAudience = false,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
                    ClockSkew = TimeSpan.FromSeconds(60),
                    IncludeTokenOnFailedValidation = false,
                    LogTokenId = false
                };
                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = context =>
                    {
                        var failureCode = context.Exception switch
                        {
                            SecurityTokenExpiredException => "TOKEN_EXPIRED",
                            SecurityTokenInvalidIssuerException => "TOKEN_ISSUER_INVALID",
                            SecurityTokenInvalidAudienceException => "TOKEN_AUDIENCE_INVALID",
                            SecurityTokenSignatureKeyNotFoundException => "TOKEN_SIGNING_KEY_UNAVAILABLE",
                            SecurityTokenInvalidSignatureException => "TOKEN_SIGNATURE_INVALID",
                            _ => "TOKEN_INVALID"
                        };
                        context.HttpContext.Items["AuthenticationFailureCode"] = failureCode;
                        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                            .CreateLogger("AgentPlatform.Api.Authentication")
                            .LogWarning("Bearer authentication rejected a request with {FailureCode}", failureCode);
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        var configurationManager = context.Options.ConfigurationManager;
                        if (configurationManager is null)
                        {
                            FailAuthentication(context, "OIDC_CONFIGURATION_ERROR", "Trusted identity metadata is unavailable.");
                            return Task.CompletedTask;
                        }

                        return ValidateMetadataAndMapAsync(context, configurationManager, oidcSettings);
                    }
                };
            });
        }

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder(authenticationScheme)
                .RequireAuthenticatedUser()
                .Build();
            options.AddPolicy("AgentRespond", policy => policy
                .AddAuthenticationSchemes(authenticationScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(OidcPrincipalMapper.ApplicationPermissionClaimType, "agent:respond"));
            options.AddPolicy("AgentUser", policy => policy
                .AddAuthenticationSchemes(authenticationScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(OidcPrincipalMapper.ApplicationPermissionClaimType, "agent:user"));
            options.AddPolicy("AgentAdmin", policy => policy
                .AddAuthenticationSchemes(authenticationScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(OidcPrincipalMapper.ApplicationPermissionClaimType, "agent:admin"));
        });

        return oidcSettings;
    }

    private static async Task ValidateMetadataAndMapAsync(
        TokenValidatedContext context,
        IConfigurationManager<OpenIdConnectConfiguration> configurationManager,
        OidcAuthenticationSettings oidcSettings)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await configurationManager.GetConfigurationAsync(context.HttpContext.RequestAborted);
        }
        catch (Exception) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
        {
            FailAuthentication(context, "OIDC_METADATA_UNAVAILABLE", "Trusted identity metadata is unavailable.");
            return;
        }

        if (!string.Equals(configuration.Issuer, oidcSettings.Issuer, StringComparison.Ordinal) ||
            !IsSameHttpsOrigin(oidcSettings.Issuer, configuration.JwksUri))
        {
            FailAuthentication(context, "OIDC_METADATA_INVALID", "Trusted identity metadata is invalid.");
            return;
        }

        if (!JwtPayloadClaimIntegrity.IsValid(
                context.SecurityToken,
                oidcSettings.SubjectClaimType,
                oidcSettings.TenantClaimType))
        {
            FailAuthentication(context, "TOKEN_CLAIM_INTEGRITY_FAILED", "Token claim integrity check failed.");
            return;
        }

        var mapper = context.HttpContext.RequestServices.GetRequiredService<OidcPrincipalMapper>();
        var identityData = mapper.Map(context.Principal, context.SecurityToken.Issuer);
        if (identityData is null)
        {
            FailAuthentication(context, "TOKEN_IDENTITY_CLAIMS_INVALID", "Required identity claims are invalid.");
            return;
        }

        context.HttpContext.RequestServices.GetRequiredService<AuthenticationContext>().Establish(identityData);
    }

    private static void FailAuthentication(TokenValidatedContext context, string failureCode, string safeFailure)
    {
        context.HttpContext.Items["AuthenticationFailureCode"] = failureCode;
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("AgentPlatform.Api.Authentication")
            .LogWarning("Bearer authentication rejected a request with {FailureCode}", failureCode);
        context.Fail(safeFailure);
    }

    private static bool IsSameHttpsOrigin(string issuer, string? jwksUri)
    {
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri) ||
            !Uri.TryCreate(jwksUri, UriKind.Absolute, out var keySetUri) ||
            issuerUri.Scheme != Uri.UriSchemeHttps ||
            keySetUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return string.Equals(
            issuerUri.GetLeftPart(UriPartial.Authority),
            keySetUri.GetLeftPart(UriPartial.Authority),
            StringComparison.OrdinalIgnoreCase);
    }
}
