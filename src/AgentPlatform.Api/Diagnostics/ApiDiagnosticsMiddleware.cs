using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace AgentPlatform.Api.Diagnostics;

/// <summary>Adds a safe correlation reference and ProblemDetails for API failures.</summary>
public sealed class ApiDiagnosticsMiddleware(RequestDelegate next, ILogger<ApiDiagnosticsMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api")) { await next(context); return; }
        // Always create a server-owned diagnostic reference; request headers are untrusted and may collide or be replayed.
        var reference = $"AP-{Guid.NewGuid():N}"[..19].ToUpperInvariant();
        context.Items["DiagnosticReference"] = reference;
        context.Response.Headers["X-Correlation-ID"] = reference;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Correlation-ID"] = reference;
            return Task.CompletedTask;
        });
        using var scope = logger.BeginScope(new Dictionary<string, object?> { ["DiagnosticReference"] = reference, ["Operation"] = context.Request.Method + " " + context.Request.Path.Value });
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
            if (context.Response.StatusCode >= 400 && buffer.Length == 0)
            {
                var (code, title, detail) = DescribeStatus(context);
                if (context.Response.StatusCode >= 500)
                    logger.LogError("API request failed with {ErrorCode}; reference {DiagnosticReference}; status {StatusCode}", code, reference, context.Response.StatusCode);
                else if (context.Response.StatusCode == StatusCodes.Status403Forbidden)
                    logger.LogWarning("API authorization denied with {ErrorCode}; reference {DiagnosticReference}; status {StatusCode}; operation {Operation}",
                        code, reference, context.Response.StatusCode, context.Request.Method + " " + context.Request.Path.Value);
                var problem = new ProblemDetails { Status = context.Response.StatusCode, Title = title, Detail = detail, Instance = context.Request.Path.Value };
                problem.Extensions["code"] = code;
                problem.Extensions["correlationId"] = reference;
                await WriteProblemAsync(context, problem, buffer);
            }
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody, context.RequestAborted);
        }
        catch (Exception exception)
        {
            logger.LogError("Unhandled API exception category {ExceptionType}; reference {DiagnosticReference}", exception.GetType().Name, reference);
            context.Response.Clear();
            buffer.SetLength(0);
            buffer.Position = 0;
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            var problem = new ProblemDetails { Status = 500, Title = "The request could not be completed", Detail = "An unexpected server error occurred.", Instance = context.Request.Path.Value };
            problem.Extensions["code"] = "UNEXPECTED_ERROR";
            problem.Extensions["correlationId"] = reference;
            await WriteProblemAsync(context, problem, buffer);
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody, context.RequestAborted);
        }
        finally { context.Response.Body = originalBody; }
    }

    private static async Task WriteProblemAsync(HttpContext context, ProblemDetails problem, Stream? buffer)
    {
        context.Response.ContentType = "application/problem+json";
        var destination = buffer ?? context.Response.Body;
        if (buffer is not null) buffer.SetLength(0);
        await JsonSerializer.SerializeAsync(destination, problem, JsonOptions, context.RequestAborted);
    }

    private static (string Code, string Title, string Detail) DescribeStatus(HttpContext context)
    {
        var status = context.Response.StatusCode;
        if (status == StatusCodes.Status401Unauthorized)
        {
            var failureCode = context.Items["AuthenticationFailureCode"] as string;
            return failureCode switch
            {
                "TOKEN_EXPIRED" => ("TOKEN_EXPIRED", "Your access token has expired", "Sign in again to continue."),
                "TOKEN_ISSUER_INVALID" => ("TOKEN_ISSUER_INVALID", "The API rejected the token issuer", "The API and identity provider issuer settings do not match."),
                "TOKEN_AUDIENCE_INVALID" => ("TOKEN_AUDIENCE_INVALID", "The API rejected the token audience", "The access token was not issued for this API. Check the API audience configuration."),
                "TOKEN_SIGNING_KEY_UNAVAILABLE" => ("TOKEN_SIGNING_KEY_UNAVAILABLE", "The API could not verify the token signature", "Check that the API can retrieve the current signing keys from the configured identity provider."),
                "TOKEN_SIGNATURE_INVALID" => ("TOKEN_SIGNATURE_INVALID", "The API could not verify the token signature", "Check that the API can retrieve the current signing keys from the configured identity provider."),
                "OIDC_METADATA_UNAVAILABLE" => ("OIDC_METADATA_UNAVAILABLE", "The API could not reach the identity provider metadata", "Check that local Keycloak is healthy and its HTTPS certificate is trusted by the API process."),
                "OIDC_CONFIGURATION_ERROR" => ("OIDC_CONFIGURATION_ERROR", "The API identity configuration needs attention", "Check the API's KeycloakLocal issuer, metadata, and JWKS configuration."),
                "OIDC_METADATA_INVALID" => ("OIDC_METADATA_INVALID", "The API identity configuration needs attention", "Check the API's KeycloakLocal issuer, metadata, and JWKS configuration."),
                "TOKEN_CLAIM_INTEGRITY_FAILED" => ("TOKEN_CLAIM_INTEGRITY_FAILED", "The API rejected inconsistent identity claims", "Sign in again. If this continues, check the identity-provider claim mappings."),
                "TOKEN_IDENTITY_CLAIMS_INVALID" => ("TOKEN_IDENTITY_CLAIMS_INVALID", "The API could not establish the authenticated identity", "Check the user's subject, tenant, and explicit application permission claims."),
                "TOKEN_INVALID" => ("TOKEN_INVALID", "The API could not validate this access token", "Sign in again. If the issue continues, check the local API authentication configuration."),
                _ when context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) => ("API_AUTHENTICATION_FAILED", "The API could not authenticate this request", "The local API may not be using the expected OIDC profile. Check its startup environment and authentication configuration."),
                _ => ("AUTHENTICATION_REQUIRED", "Authentication required", "Sign in with a valid session to continue.")
            };
        }
        return status switch
        {
            400 => ("VALIDATION_FAILED", "Request validation failed", "Review the submitted fields and try again."),
            403 => ("ACCESS_DENIED", "Access denied", "You do not have permission to perform this operation."),
            404 => ("NOT_FOUND", "Resource not found", "Check the requested resource and try again."),
            408 or 504 => ("API_TIMEOUT", "Request timed out", "Check API availability and retry if the operation is safe."),
            409 => ("REQUEST_CONFLICT", "Request conflict", "Refresh the current information before trying again."),
            422 => ("VALIDATION_FAILED", "Request validation failed", "Review the submitted fields and try again."),
            429 => ("RATE_LIMITED", "Too many requests", "Wait briefly before trying again."),
            502 or 503 => ("API_UNAVAILABLE", "Service unavailable", "Check that the local API is running, then retry."),
            >= 500 => ("UNEXPECTED_ERROR", "Request could not be completed", "An unexpected server error occurred."),
            _ => ("REQUEST_FAILED", "Request could not be completed", "Review the request and try again.")
        };
    }
}
