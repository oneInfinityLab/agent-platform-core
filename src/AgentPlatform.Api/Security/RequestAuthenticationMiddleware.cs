namespace AgentPlatform.Api.Security;

public sealed class RequestAuthenticationMiddleware(
    IRequestIdentityValidator identityValidator,
    AuthenticationContext authenticationContext) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization[prefix.Length..].Trim();
            if (token.Length > 0)
            {
                ValidatedIdentityData? validatedIdentity;
                try
                {
                    // Never log bearer tokens or identity claims. Validators must redact credential-bearing diagnostics.
                    validatedIdentity = await identityValidator.ValidateBearerTokenAsync(token, context.RequestAborted);
                }
                catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // Validation failures fail closed without logging a token or validator exception details.
                    validatedIdentity = null;
                }

                if (validatedIdentity is not null) authenticationContext.Establish(validatedIdentity);
            }
        }

        await next(context);
    }
}
