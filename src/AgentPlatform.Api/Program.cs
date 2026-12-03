using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IModelProvider, MockModelProvider>();
builder.Services.AddScoped<IAgentOrchestrator, AgentOrchestrator>();

var app = builder.Build();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("ok")))
    .WithName("GetHealth");

app.MapPost(
        "/api/agent/responses",
        async (
            AgentRequest? request,
            IAgentOrchestrator orchestrator,
            CancellationToken cancellationToken) =>
        {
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

            var response = await orchestrator.RespondAsync(request, cancellationToken);
            return Results.Ok(response);
        })
    .WithName("CreateAgentResponse");

app.Run();

internal sealed record HealthResponse(string Status);
