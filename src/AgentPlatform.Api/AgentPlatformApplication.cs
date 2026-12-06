using System.ClientModel;
using System.Text.Json;
using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Diagnostics;
using AgentPlatform.Api.Tools;
using AgentPlatform.Api.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OpenAI;

namespace AgentPlatform.Api;

/// <summary>Composes the local API host and its mandatory authentication/authorization boundaries.</summary>
public static class AgentPlatformApplication
{
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var services = builder.Services;
        var modelSettings = ModelProviderSettings.Read(builder.Configuration);
        var promptRegistry = PromptRegistry.FromConfiguration(builder.Configuration);
        var usageGuard = InMemoryTenantUsageGuard.FromConfiguration(builder.Configuration);

        services.TryAddSingleton<IPromptRegistry>(promptRegistry);
        services.TryAddSingleton<ITenantUsageGuard>(usageGuard);
        if (modelSettings.Kind == ModelProviderKind.OpenAI)
        {
            services.TryAddSingleton<IModelProvider>(_ =>
            {
                var chatService = modelSettings.Endpoint is null
                    ? new OpenAIChatCompletionService(modelSettings.ModelId!, modelSettings.ApiKey!)
                    : new OpenAIChatCompletionService(
                        modelSettings.ModelId!,
                        new OpenAIClient(
                            new ApiKeyCredential(modelSettings.ApiKey!),
                            new OpenAIClientOptions { Endpoint = modelSettings.Endpoint }));
                return new SemanticKernelModelProvider(
                    chatService,
                    pinnedModelId: modelSettings.ModelId!,
                    providerName: "openai",
                    timeout: modelSettings.Timeout,
                    maxRetries: modelSettings.MaxRetries);
            });
        }
        else
        {
            services.TryAddSingleton<IModelProvider, MockModelProvider>();
        }
        services.TryAddScoped<IAgentOrchestrator, AgentOrchestrator>();
        services.TryAddSingleton(_ => ToolRegistryFactory.CreateLocalReadOnlyRegistry());
        services.TryAddSingleton<ReadOnlyToolExecutor>();
        var persistencePath = builder.Configuration["Persistence:FilePath"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentPlatformCore", "conversations.json");
        services.TryAddSingleton<IConversationStore>(_ => new JsonFileConversationStore(persistencePath));
        services.TryAddSingleton<McpApprovalWorkflow>();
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

        ApiNetworkBindingPolicy.ValidateAndConfigure(builder.WebHost, builder.Configuration, services);

        var app = builder.Build();
        app.Logger.LogInformation(
            "Authentication profile {AuthenticationProfile} is active in environment {EnvironmentName}; model provider {ModelProviderKind}; prompt version {PromptVersion}",
            oidcSettings is null ? "RejectAll" : "OIDC-JWT",
            app.Environment.EnvironmentName,
            modelSettings.Kind,
            promptRegistry.GetActivePrompt().Version);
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
        app.MapGet("/api/conversations", async (IAuthenticationContextAccessor context, IConversationStore store, CancellationToken cancellationToken) =>
        {
            var identity = context.Identity;
            return identity is null ? Results.Unauthorized() : Results.Ok(await store.ListAsync(identity.UserId, identity.TenantId, cancellationToken));
        }).WithName("ListConversations").RequireAuthorization("AgentUser");
        app.MapPost("/api/conversations", async (IAuthenticationContextAccessor context, IConversationStore store, CancellationToken cancellationToken) =>
        {
            var identity = context.Identity;
            return identity is null ? Results.Unauthorized() : Results.Ok(await store.CreateAsync(identity.UserId, identity.TenantId, cancellationToken));
        }).WithName("CreateConversation").RequireAuthorization("AgentUser");
        app.MapGet("/api/conversations/{id}", async (string id, IAuthenticationContextAccessor context, IConversationStore store, CancellationToken cancellationToken) =>
        {
            var identity = context.Identity;
            if (identity is null) return Results.Unauthorized();
            var conversation = await store.GetAsync(identity.UserId, identity.TenantId, id, cancellationToken);
            return conversation is null ? Results.NotFound() : Results.Ok(conversation);
        }).WithName("GetConversation").RequireAuthorization("AgentUser");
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

        app.MapPost("/api/tools/invoke", HandleToolInvocationAsync)
            .WithName("InvokeReadOnlyTool")
            .RequireAuthorization("AgentRespond");
        app.MapPost("/api/mcp/approvals", async (McpApprovalRequest? request, McpApprovalWorkflow workflow, IAuthenticationContextAccessor context, CancellationToken cancellationToken) =>
        {
            if (request is null) return Results.BadRequest();
            try
            {
                if (request.ConversationId is not null && !Guid.TryParseExact(request.ConversationId, "N", out _)) return Results.BadRequest();
                var approvalId = await workflow.RequestAsync(request.ToolId, request.Arguments, context.Identity, cancellationToken, request.ConversationId);
                return Results.Ok(new McpApprovalResponse(approvalId.ToString("D"), "pending"));
            }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
            catch (ArgumentException) { return Results.BadRequest(); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
        }).WithName("RequestMcpApproval").RequireAuthorization("AgentRespond");

        app.MapGet("/api/mcp/approvals", async (McpApprovalWorkflow workflow, IAuthenticationContextAccessor context, CancellationToken cancellationToken) =>
        {
            try { return Results.Ok(await workflow.ListPendingAsync(context.Identity, cancellationToken)); }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        }).WithName("ListPendingMcpApprovals").RequireAuthorization("AgentAdmin");

        app.MapGet("/api/mcp/approvals/{approvalId}", async (string approvalId, McpApprovalWorkflow workflow, IAuthenticationContextAccessor context, CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(approvalId, out var id)) return Results.BadRequest();
            try
            {
                var status = await workflow.GetStatusAsync(id, context.Identity, cancellationToken);
                return status is null ? Results.NotFound() : Results.Ok(status);
            }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        }).WithName("GetMcpApprovalStatus").RequireAuthorization("AgentRespond");

        app.MapPost("/api/mcp/approvals/{approvalId}/approve", async (string approvalId, McpApprovalWorkflow workflow, IAuthenticationContextAccessor context, CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(approvalId, out var id)) return Results.BadRequest();
            try
            {
                await workflow.ApproveAsync(id, context.Identity, cancellationToken);
                return Results.NoContent();
            }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
            catch (InvalidOperationException) { return Results.Conflict(); }
        }).WithName("ApproveMcpRequest").RequireAuthorization("AgentAdmin");

        app.MapPost("/api/mcp", HandleMcpJsonRpcAsync).WithName("LocalMcpJsonRpc").RequireAuthorization("AgentRespond");
        return app;
    }

    private static async Task<IResult> HandleToolInvocationAsync(
        ToolInvocationRequest? request,
        ReadOnlyToolExecutor executor,
        IAuthenticationContextAccessor authenticationContext,
        CancellationToken cancellationToken)
    {
        if (authenticationContext.Identity is not { } identity) return Results.Unauthorized();
        if (request is null || string.IsNullOrWhiteSpace(request.ToolId)) return Results.BadRequest();
        if (request.ConversationId is not null && !Guid.TryParseExact(request.ConversationId, "N", out _)) return Results.BadRequest();
        try
        {
            var result = await executor.ExecuteAsync(request.ToolId, request.Arguments, identity, cancellationToken, request.ConversationId);
            return Results.Ok(new ToolInvocationResponse(request.ToolId, result));
        }
        catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        catch (ArgumentException) { return Results.BadRequest(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return Results.StatusCode(StatusCodes.Status504GatewayTimeout); }
    }
    private static async Task<IResult> HandleMcpJsonRpcAsync(McpJsonRpcRequest? request, ToolRegistry registry, McpApprovalWorkflow workflow, IAuthenticationContextAccessor context, CancellationToken cancellationToken)
    {
        if (request is null || request.Jsonrpc != "2.0" || request.Id.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return Results.BadRequest();
        object result;
        if (request.Method == "tools/list")
        {
            result = new { tools = registry.Definitions.Select(tool => new { name = tool.Id, description = tool.Purpose, inputSchema = tool.InputSchema, requiredPermission = tool.RequiredPermission, sideEffect = tool.SideEffect.ToString(), timeoutMilliseconds = (int)tool.Timeout.TotalMilliseconds, maxInputBytes = tool.MaxInputBytes, maxOutputBytes = tool.MaxOutputBytes, execution = tool.SideEffect == ToolSideEffect.ReadOnly ? "available" : "unavailable" }) };
        }
        else if (request.Method == "tools/call")
        {
            if (request.Params.ValueKind != JsonValueKind.Object || !request.Params.TryGetProperty("approvalId", out var approvalValue) || !Guid.TryParse(approvalValue.GetString(), out var approvalId)) return Results.BadRequest();
            try
            {
                var output = await workflow.ExecuteApprovedAsync(approvalId, context.Identity, cancellationToken);
                result = new { content = new[] { new { type = "text", text = output.GetRawText() } }, isError = false };
            }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
            catch (InvalidOperationException) { return Results.Conflict(); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
        }
        else return Results.Json(new { jsonrpc = "2.0", id = request.Id, error = new { code = -32601, message = "Method not found" } }, statusCode: 200);
        return Results.Json(new { jsonrpc = "2.0", id = request.Id, result });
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
        IConversationStore conversationStore,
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

        if (request.ConversationId is not null && !Guid.TryParseExact(request.ConversationId, "N", out _))
        {
            return ValidationProblem(httpContext, new Dictionary<string, string[]> { ["conversationId"] = new[] { "The conversation identifier is invalid." } });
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
            var response = await orchestrator.RespondAsync(request, identity, cancellationToken);
            var conversation = await conversationStore.AppendTurnAsync(identity.UserId, identity.TenantId, request.ConversationId, request.Message, response.Message, cancellationToken);
            return Results.Ok(response with { ConversationId = conversation.Id });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (TenantRateLimitExceededException)
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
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
