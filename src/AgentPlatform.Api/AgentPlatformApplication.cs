using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Composition;
using AgentPlatform.Api.Diagnostics;
using AgentPlatform.Api.Endpoints;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Tools;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentPlatform.Api;

/// <summary>Composes the local API host and its mandatory authentication/authorization boundaries.</summary>
public static class AgentPlatformApplication
{
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var services = builder.Services;
        var (modelSettings, persistenceSettings, promptRegistry) = services.AddPlatformCoreServices(builder.Configuration);

        services.TryAddScoped<IAgentOrchestrator, AgentOrchestrator>();
        services.TryAddSingleton(_ => ToolRegistryFactory.CreateLocalReadOnlyRegistry());
        services.TryAddSingleton<ReadOnlyToolExecutor>();
        services.TryAddSingleton<McpApprovalWorkflow>();
        services.AddScoped<AuthenticationContext>();
        services.AddScoped<IAuthenticationContextAccessor>(provider => provider.GetRequiredService<AuthenticationContext>());
        services.TryAddSingleton<IApplicationAuthorizer, DenyByDefaultApplicationAuthorizer>();

        ConfigureLoopbackCors(services, builder.Configuration);
        var oidcSettings = services.AddPlatformAuthenticationAndAuthorization(builder.Configuration);
        ApiNetworkBindingPolicy.ValidateAndConfigure(builder.WebHost, builder.Configuration, services);

        var app = builder.Build();
        if (persistenceSettings.Kind == PersistenceProviderKind.PostgreSQL &&
            !string.Equals(builder.Configuration["Persistence:AutoInitialize"], "false", StringComparison.OrdinalIgnoreCase))
        {
            var dbFactory = app.Services.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<Persistence.AgentPlatformDbContext>>();
            Persistence.AgentPlatformDatabaseInitializer.InitializeAsync(dbFactory).GetAwaiter().GetResult();
        }
        app.Logger.LogInformation(
            "Authentication profile {AuthenticationProfile} is active in environment {EnvironmentName}; model provider {ModelProviderKind}; persistence {PersistenceKind}; prompt version {PromptVersion}",
            oidcSettings is null ? "RejectAll" : "OIDC-JWT",
            app.Environment.EnvironmentName,
            modelSettings.Kind,
            persistenceSettings.Kind,
            promptRegistry.GetActivePrompt().Version);

        app.UseMiddleware<ApiDiagnosticsMiddleware>();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAgentPlatformEndpoints();

        return app;
    }

    private static void ConfigureLoopbackCors(IServiceCollection services, IConfiguration configuration)
    {
        var allowedFrontendOrigin = configuration["Cors:AllowedOrigin"] ?? "http://127.0.0.1:5173";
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
    }
}
