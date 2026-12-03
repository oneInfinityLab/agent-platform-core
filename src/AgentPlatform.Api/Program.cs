using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Security;

var builder = WebApplication.CreateBuilder(args);
ApiNetworkBindingPolicy.ValidateAndConfigure(builder.WebHost, builder.Configuration);
builder.Services.AddSingleton<IModelProvider, MockModelProvider>();
builder.Services.AddScoped<IAgentOrchestrator, AgentOrchestrator>();
builder.Services.AddScoped<AuthenticationContext>();
builder.Services.AddScoped<IAuthenticationContextAccessor>(services => services.GetRequiredService<AuthenticationContext>());
builder.Services.AddScoped<RequestAuthenticationMiddleware>();
builder.Services.AddSingleton<IRequestIdentityValidator, RejectAllRequestIdentityValidator>();
builder.Services.AddSingleton<IApplicationAuthorizer, DenyByDefaultApplicationAuthorizer>();

var app = builder.Build();
app.UseMiddleware<RequestAuthenticationMiddleware>();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
    .WithName("GetHealth");

app.MapPost(
        "/api/agent/responses",
        async (
            AgentRequest? request,
            IAgentOrchestrator orchestrator,
            IAuthenticationContextAccessor authenticationContext,
            CancellationToken cancellationToken) =>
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

            try
            {
                var response = await orchestrator.RespondAsync(request, identity, cancellationToken);
                return Results.Ok(response);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.StatusCode(403);
            }
        })
    .WithName("CreateAgentResponse");

app.Run();

internal sealed record HealthResponse(string Status);
