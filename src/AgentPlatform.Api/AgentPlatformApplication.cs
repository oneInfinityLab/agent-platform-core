using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Diagnostics;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentPlatform.Api;

/// <summary>Composes the local API host and its mandatory authentication/authorization boundaries.</summary>
public static class AgentPlatformApplication
{
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var services = builder.Services;
        services.TryAddSingleton<IModelProvider, MockModelProvider>();
        services.TryAddScoped<IAgentOrchestrator, AgentOrchestrator>();
        services.AddScoped<AuthenticationContext>();
        services.AddScoped<IAuthenticationContextAccessor>(provider => provider.GetRequiredService<AuthenticationContext>());
        services.TryAddSingleton<IApplicationAuthorizer, DenyByDefaultApplicationAuthorizer>();
        services.TryAddSingleton<IResourceOwnershipLookup>(_ => new InMemoryResourceOwnershipLookup());

        var allowedFrontendOrigin = builder.Configuration["Cors:AllowedOrigin"] ?? "http://127.0.0.1:5173";
        if (!Uri.TryCreate(allowedFrontendOrigin, UriKind.Absolute, out var frontendUri) || frontendUri is null ||
            !string.IsNullOrEmpty(frontendUri.UserInfo) ||
            !string.IsNullOrEmpty(frontendUri.Query) ||
            !string.IsNullOrEmpty(frontendUri.Fragment) ||
            frontendUri.AbsolutePath != "/" ||
            !frontendUri.IsLoopback ||
            frontendUri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("Cors:AllowedOrigin must be one explicit loopback HTTP(S) origin.");
        }
        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(frontendUri.GetLeftPart(UriPartial.Authority))
            .WithExposedHeaders("X-Correlation-ID")
            .AllowAnyHeader()
            .AllowAnyMethod()));

        var oidcSettings = OidcAuthenticationSettings.Read(builder.Configuration);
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
                        new HttpClientHandler { AllowAutoRedirect = false });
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

        ApiNetworkBindingPolicy.ValidateAndConfigure(builder.WebHost, builder.Configuration, services);

        var app = builder.Build();
        app.Logger.LogInformation(
            "Authentication profile {AuthenticationProfile} is active in environment {EnvironmentName}",
            oidcSettings is null ? "RejectAll" : "OIDC-JWT",
            app.Environment.EnvironmentName);
        app.UseMiddleware<ApiDiagnosticsMiddleware>();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/health", () => Results.Ok(new HealthResponse("ok")))
            .WithName("GetRootHealth")
            .AllowAnonymous();
        app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
            .WithName("GetHealth")
            .AllowAnonymous();
        app.MapGet("/api/session", () => Results.Ok(new AccessResponse("authenticated")))
            .WithName("GetAuthenticatedSession")
            .RequireAuthorization();
        app.MapGet("/api/user", () => Results.Ok(new AccessResponse("user")))
            .WithName("GetUserAccess")
            .RequireAuthorization("AgentUser");
        app.MapGet("/api/admin", () => Results.Ok(new AccessResponse("administrator")))
            .WithName("GetAdminAccess")
            .RequireAuthorization("AgentAdmin");
        var agentEndpoint = app.MapPost("/api/agent/responses", HandleAgentResponseAsync)
            .WithName("CreateAgentResponse");
        agentEndpoint.RequireAuthorization("AgentRespond");
        return app;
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

    private static async Task<IResult> HandleAgentResponseAsync(
        AgentRequest? request,
        HttpContext httpContext,
        IAgentOrchestrator orchestrator,
        IAuthenticationContextAccessor authenticationContext,
        IApplicationAuthorizer authorizer,
        CancellationToken cancellationToken)
    {
        var identity = authenticationContext.Identity;
        if (identity is null) return Results.Unauthorized();
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            return ValidationProblem(httpContext, new Dictionary<string, string[]> { ["message"] = new[] { "A non-empty message is required." } });
        }

        if (request.Message.Length > 4000)
        {
            return ValidationProblem(httpContext, new Dictionary<string, string[]> { ["message"] = new[] { "The message must be 4,000 characters or fewer." } });
        }

        if (request.ResourceId is not null && (string.IsNullOrWhiteSpace(request.ResourceId) || request.ResourceId.Length > 256))
        {
            return ValidationProblem(httpContext, new Dictionary<string, string[]> { ["resourceId"] = new[] { "A resource identifier must be non-empty and 256 characters or fewer." } });
        }

        var resource = string.IsNullOrWhiteSpace(request.ResourceId)
            ? null
            : new ResourceReference("agent-context", request.ResourceId);
        if (!await authorizer.IsAuthorizedAsync(identity, "agent:respond", resource, cancellationToken))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        try
        {
            return Results.Ok(await orchestrator.RespondAsync(request, identity, cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
    }

    private sealed record HealthResponse(string Status);
    private sealed record AccessResponse(string Access);

    private static IResult ValidationProblem(HttpContext context, IDictionary<string, string[]> errors)
    {
        var reference = context.Items["DiagnosticReference"] as string;
        return Results.ValidationProblem(errors, statusCode: StatusCodes.Status400BadRequest,
            title: "Request validation failed",
            extensions: new Dictionary<string, object?> { ["code"] = "VALIDATION_FAILED", ["correlationId"] = reference ?? string.Empty });
    }
}
