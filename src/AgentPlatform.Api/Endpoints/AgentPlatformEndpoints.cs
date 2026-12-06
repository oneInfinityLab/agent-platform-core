using System.Text.Json;
using AgentPlatform.Api.Agents;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;
using AgentPlatform.Api.Tools;

namespace AgentPlatform.Api.Endpoints;

internal static class AgentPlatformEndpoints
{
    public static WebApplication MapAgentPlatformEndpoints(this WebApplication app)
    {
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

        app.MapGet("/api/receipts", async (IAuthenticationContextAccessor context, IInferenceReceiptStore receipts, CancellationToken cancellationToken) =>
        {
            var identity = context.Identity;
            return identity is null ? Results.Unauthorized() : Results.Ok(await receipts.ListAsync(identity.UserId, identity.TenantId, cancellationToken));
        }).WithName("ListInferenceReceipts").RequireAuthorization("AgentUser");

        app.MapPost("/api/knowledge/documents", async (KnowledgeDocumentUpsertRequest? request, IAuthenticationContextAccessor context, IKnowledgeSearchStore knowledge, CancellationToken cancellationToken) =>
        {
            var identity = context.Identity;
            if (identity is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(identity.TenantId)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (request is null ||
                string.IsNullOrWhiteSpace(request.Id) || request.Id.Length > 80 ||
                string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
                string.IsNullOrWhiteSpace(request.Description) || request.Description.Length > 2000)
            {
                return Results.BadRequest();
            }

            var category = string.IsNullOrWhiteSpace(request.Category) ? "general" : request.Category.Trim();
            if (category.Length > 64) return Results.BadRequest();

            await knowledge.UpsertAsync(identity.TenantId, request.Id.Trim(), request.Name.Trim(), request.Description.Trim(), category, cancellationToken);
            return Results.Ok(new KnowledgeDocumentItem(request.Id.Trim(), request.Name.Trim(), request.Description.Trim(), category));
        }).WithName("UpsertKnowledgeDocument").RequireAuthorization("AgentAdmin");

        app.MapGet("/api/session", () => Results.Ok(new AccessResponse("authenticated")))
            .WithName("GetAuthenticatedSession")
            .RequireAuthorization();
        app.MapGet("/api/user", () => Results.Ok(new AccessResponse("user")))
            .WithName("GetUserAccess")
            .RequireAuthorization("AgentUser");
        app.MapGet("/api/admin", () => Results.Ok(new AccessResponse("administrator")))
            .WithName("GetAdminAccess")
            .RequireAuthorization("AgentAdmin");

        app.MapPost("/api/agent/responses", HandleAgentResponseAsync)
            .WithName("CreateAgentResponse")
            .RequireAuthorization("AgentRespond");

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

        app.MapPost("/api/mcp", HandleMcpJsonRpcAsync)
            .WithName("LocalMcpJsonRpc")
            .RequireAuthorization("AgentRespond");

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

    private static async Task<IResult> HandleMcpJsonRpcAsync(
        McpJsonRpcRequest? request,
        ToolRegistry registry,
        McpApprovalWorkflow workflow,
        IAuthenticationContextAccessor context,
        CancellationToken cancellationToken)
    {
        if (request is null || request.Jsonrpc != "2.0" || request.Id.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return Results.BadRequest();
        object result;
        if (request.Method == "tools/list")
        {
            result = new
            {
                tools = registry.Definitions.Select(tool => new
                {
                    name = tool.Id,
                    description = tool.Purpose,
                    inputSchema = tool.InputSchema,
                    requiredPermission = tool.RequiredPermission,
                    sideEffect = tool.SideEffect.ToString(),
                    timeoutMilliseconds = (int)tool.Timeout.TotalMilliseconds,
                    maxInputBytes = tool.MaxInputBytes,
                    maxOutputBytes = tool.MaxOutputBytes,
                    execution = tool.SideEffect == ToolSideEffect.ReadOnly ? "available" : "unavailable"
                })
            };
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
        else
        {
            return Results.Json(new { jsonrpc = "2.0", id = request.Id, error = new { code = -32601, message = "Method not found" } }, statusCode: 200);
        }

        return Results.Json(new { jsonrpc = "2.0", id = request.Id, result });
    }

    private static async Task<IResult> HandleAgentResponseAsync(
        AgentRequest? request,
        HttpContext httpContext,
        IAgentOrchestrator orchestrator,
        IAuthenticationContextAccessor authenticationContext,
        IApplicationAuthorizer authorizer,
        IConversationStore conversationStore,
        IInferenceReceiptStore receiptStore,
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
            var correlationId = httpContext.Items["DiagnosticReference"] as string ?? Guid.NewGuid().ToString("N");

            await receiptStore.RecordAsync(
                new InferenceReceiptRecord(
                    CorrelationId: correlationId,
                    OwnerUserId: identity.UserId,
                    TenantId: identity.TenantId,
                    ConversationId: conversation.Id,
                    ModelProvider: response.ModelProvider,
                    PinnedModelId: response.ModelVersion ?? response.ModelProvider,
                    ResolvedModelVersion: response.ModelVersion ?? response.ModelProvider,
                    PromptVersion: response.PromptVersion ?? "v1",
                    PromptTokens: response.PromptTokens ?? 0,
                    CompletionTokens: response.CompletionTokens ?? 0,
                    LatencyMs: response.LatencyMs ?? 0,
                    CreatedAt: response.CreatedAt),
                cancellationToken);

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
    private sealed record KnowledgeDocumentUpsertRequest(string Id, string Name, string Description, string? Category = null);

    private static IResult ValidationProblem(HttpContext context, IDictionary<string, string[]> errors)
    {
        var reference = context.Items["DiagnosticReference"] as string;
        return Results.ValidationProblem(
            errors,
            statusCode: StatusCodes.Status400BadRequest,
            title: "Request validation failed",
            extensions: new Dictionary<string, object?> { ["code"] = "VALIDATION_FAILED", ["correlationId"] = reference ?? string.Empty });
    }
}
