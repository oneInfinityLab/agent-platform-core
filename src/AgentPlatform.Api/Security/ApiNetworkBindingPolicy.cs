using System.Net;
using AgentPlatform.Api.Agents;
using Microsoft.Extensions.DependencyInjection;

namespace AgentPlatform.Api.Security;

public static class ApiNetworkBindingPolicy
{
    public const string DefaultLoopbackUrl = "http://127.0.0.1:5080";

    public static void ValidateAndConfigure(
        IWebHostBuilder webHost,
        IConfiguration configuration,
        IServiceCollection services)
    {
        if (HasTrustedAuthenticationPipeline(services)) return;

        var urls = new List<string>();
        AddUrls(urls, configuration["urls"]);
        AddUrls(urls, webHost.GetSetting(WebHostDefaults.ServerUrlsKey));
        AddUrls(urls, configuration["http_ports"]);
        AddUrls(urls, configuration["https_ports"]);
        AddUrls(urls, webHost.GetSetting("http_ports"));
        AddUrls(urls, webHost.GetSetting("https_ports"));

        var endpoints = configuration.GetSection("Kestrel:Endpoints").GetChildren().ToArray();
        if (endpoints.Any(endpoint => string.IsNullOrWhiteSpace(endpoint["Url"])))
        {
            throw new InvalidOperationException("A Kestrel endpoint must declare a loopback URL while trusted authentication is unavailable.");
        }

        urls.AddRange(endpoints.Select(endpoint => endpoint["Url"]!));
        if (urls.Any(url => !IsLoopbackUrl(url)))
        {
            throw new InvalidOperationException("Unsafe network binding is not allowed while the reject-all identity validator is active. Bind the API to localhost, 127.0.0.1, or ::1.");
        }

        if (urls.Count == 0) webHost.UseUrls(DefaultLoopbackUrl);
    }

    private static bool HasTrustedAuthenticationPipeline(IServiceCollection services)
    {
        var validator = services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(IRequestIdentityValidator));
        var trustedValidator = (validator?.ImplementationType is { } validatorType &&
                               typeof(ITrustedRequestIdentityValidator).IsAssignableFrom(validatorType)) ||
                              validator?.ImplementationInstance is ITrustedRequestIdentityValidator;
        var authorizer = services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(IApplicationAuthorizer));
        var trustedAuthorizer = (authorizer?.ImplementationType is { } authorizerType &&
                                typeof(ITrustedApplicationAuthorizer).IsAssignableFrom(authorizerType)) ||
                               authorizer?.ImplementationInstance is ITrustedApplicationAuthorizer;

        return trustedValidator && trustedAuthorizer &&
               services.Any(descriptor => descriptor.ServiceType == typeof(RequestAuthenticationMiddleware)) &&
               services.Any(descriptor => descriptor.ServiceType == typeof(IAuthenticationContextAccessor)) &&
               services.Any(descriptor => descriptor.ServiceType == typeof(IAgentOrchestrator));
    }

    private static void AddUrls(ICollection<string> urls, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        foreach (var url in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) urls.Add(url);
    }

    private static bool IsLoopbackUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return false;

        var host = uri.DnsSafeHost.Trim('[', ']');
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
    }
}
