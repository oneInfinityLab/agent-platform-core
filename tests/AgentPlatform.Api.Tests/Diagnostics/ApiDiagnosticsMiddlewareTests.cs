using System.Text.Json;
using AgentPlatform.Api.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AgentPlatform.Api.Tests.Diagnostics;

public sealed class ApiDiagnosticsMiddlewareTests
{
    [Fact]
    public async Task Replaces_caller_supplied_reference_with_server_reference_in_header_and_problem_details()
    {
        var context = CreateContext("AP-1234ABCD");
        var middleware = new ApiDiagnosticsMiddleware(_ => { context.Response.StatusCode = 401; return Task.CompletedTask; }, NullLogger<ApiDiagnosticsMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        var reference = context.Response.Headers["X-Correlation-ID"].ToString();
        Assert.Matches("^AP-[A-F0-9]{16}$", reference);
        Assert.NotEqual("AP-1234ABCD", reference);
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("AUTHENTICATION_REQUIRED", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(reference, problem.RootElement.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task Replaces_untrusted_reference_with_generated_safe_reference()
    {
        var context = CreateContext("Bearer marker");
        var middleware = new ApiDiagnosticsMiddleware(_ => { context.Response.StatusCode = 403; return Task.CompletedTask; }, NullLogger<ApiDiagnosticsMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.Matches("^AP-[A-F0-9]{16}$", context.Response.Headers["X-Correlation-ID"].ToString());
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("ACCESS_DENIED", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Logs_authorization_denial_with_reference_and_operation_without_credentials()
    {
        var context = CreateContext("AP-CE0673CCA01F4759");
        context.Request.Headers.Authorization = "Bearer synthetic-marker";
        var logger = new CaptureLogger();
        var middleware = new ApiDiagnosticsMiddleware(_ => { context.Response.StatusCode = 403; return Task.CompletedTask; }, logger);

        await middleware.InvokeAsync(context);

        var log = Assert.Single(logger.Messages);
        var reference = context.Response.Headers["X-Correlation-ID"].ToString();
        Assert.Matches("^AP-[A-F0-9]{16}$", reference);
        Assert.Contains(reference, log, StringComparison.Ordinal);
        Assert.DoesNotContain("AP-CE0673CCA01F4759", log, StringComparison.Ordinal);
        Assert.Contains("GET /api/user", log, StringComparison.Ordinal);
        Assert.Contains("ACCESS_DENIED", log, StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-marker", log, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("TOKEN_EXPIRED")]
    [InlineData("TOKEN_ISSUER_INVALID")]
    [InlineData("TOKEN_AUDIENCE_INVALID")]
    [InlineData("TOKEN_SIGNING_KEY_UNAVAILABLE")]
    [InlineData("TOKEN_SIGNATURE_INVALID")]
    [InlineData("OIDC_METADATA_UNAVAILABLE")]
    [InlineData("OIDC_METADATA_INVALID")]
    [InlineData("TOKEN_CLAIM_INTEGRITY_FAILED")]
    public async Task Preserves_safe_token_validation_failure_category_in_401_problem(string failureCode)
    {
        var context = CreateContext("AP-1234ABCD");
        context.Request.Headers.Authorization = "Bearer synthetic-test-value";
        context.Items["AuthenticationFailureCode"] = failureCode;
        var middleware = new ApiDiagnosticsMiddleware(_ => { context.Response.StatusCode = 401; return Task.CompletedTask; }, NullLogger<ApiDiagnosticsMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(failureCode, problem.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("synthetic-test-value", problem.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bearer_request_with_no_authentication_failure_detail_is_not_mislabeled_as_missing_identity()
    {
        var context = CreateContext("AP-1234ABCD");
        context.Request.Headers.Authorization = "Bearer synthetic-test-value";
        var middleware = new ApiDiagnosticsMiddleware(_ => { context.Response.StatusCode = 401; return Task.CompletedTask; }, NullLogger<ApiDiagnosticsMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("API_AUTHENTICATION_FAILED", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unexpected_exception_returns_safe_problem_without_exception_text()
    {
        const string secret = "private exception detail marker";
        var context = CreateContext(null);
        var middleware = new ApiDiagnosticsMiddleware(_ => throw new InvalidOperationException(secret), NullLogger<ApiDiagnosticsMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var response = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("UNEXPECTED_ERROR", response, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, response, StringComparison.Ordinal);
        Assert.DoesNotContain("stack", response, StringComparison.OrdinalIgnoreCase);
    }

    private static DefaultHttpContext CreateContext(string? correlationId)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = "/api/user";
        context.Response.Body = new MemoryStream();
        if (correlationId is not null) context.Request.Headers["X-Correlation-ID"] = correlationId;
        return context;
    }

    private sealed class CaptureLogger : ILogger<ApiDiagnosticsMiddleware>
    {
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
