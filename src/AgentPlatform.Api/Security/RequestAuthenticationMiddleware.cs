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
                var identity = await identityValidator.ValidateBearerTokenAsync(token, context.RequestAborted);
                if (identity is not null) authenticationContext.Establish(identity);
            }
        }
        await next(context);
    }
}
