namespace AgentPlatform.Api.Security;

/// <summary>Limits JwtBearer metadata and JWKS HTTP requests to the configured HTTPS issuer origin.</summary>
internal sealed class OidcOriginRestrictedHandler : DelegatingHandler
{
    private readonly Uri _issuer;

    public OidcOriginRestrictedHandler(string issuer, HttpMessageHandler innerHandler) : base(innerHandler)
    {
        ArgumentNullException.ThrowIfNull(innerHandler);
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var parsedIssuer) || parsedIssuer.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("An HTTPS issuer is required.", nameof(issuer));

        _issuer = parsedIssuer;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var destination = request.RequestUri;
        if (destination is null ||
            destination.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(
                _issuer.GetLeftPart(UriPartial.Authority),
                destination.GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new HttpRequestException("OIDC metadata requests are restricted to the configured HTTPS issuer origin.");
        }

        return base.SendAsync(request, cancellationToken);
    }
}
