using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;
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
        services.AddScoped<RequestAuthenticationMiddleware>();
        services.TryAddSingleton<IRequestIdentityValidator, RejectAllRequestIdentityValidator>();
        services.TryAddSingleton<IApplicationAuthorizer, DenyByDefaultApplicationAuthorizer>();
        services.TryAddSingleton<IResourceOwnershipLookup>(_ => new InMemoryResourceOwnershipLookup());

        ApiNetworkBindingPolicy.ValidateAndConfigure(builder.WebHost, builder.Configuration, services);

        var app = builder.Build();
        app.UseMiddleware<RequestAuthenticationMiddleware>();
        app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok"))).WithName("GetHealth");
        app.MapPost("/api/agent/responses", HandleAgentResponseAsync).WithName("CreateAgentResponse");
        return app;
    }

    private static async Task<IResult> HandleAgentResponseAsync(
        AgentRequest? request,
        IAgentOrchestrator orchestrator,
        IAuthenticationContextAccessor authenticationContext,
        IApplicationAuthorizer authorizer,
        CancellationToken cancellationToken)
    {
        var identity = authenticationContext.Identity;
        if (identity is null) return Results.Unauthorized();
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["message"] = new[] { "A non-empty message is required." }
            });
        }

        if (request.Message.Length > 4000)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["message"] = new[] { "The message must be 4,000 characters or fewer." }
            });
        }

        if (request.ResourceId is not null && (string.IsNullOrWhiteSpace(request.ResourceId) || request.ResourceId.Length > 256))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["resourceId"] = new[] { "A resource identifier must be non-empty and 256 characters or fewer." }
            });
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
}
