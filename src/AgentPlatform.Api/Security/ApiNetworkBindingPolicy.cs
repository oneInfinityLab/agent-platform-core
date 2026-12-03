using System.Net;

namespace AgentPlatform.Api.Security;

public static class ApiNetworkBindingPolicy
{
    public const string DefaultLoopbackUrl = "http://127.0.0.1:5080";

    public static void ValidateAndConfigure(IWebHostBuilder webHost, IConfiguration configuration, bool trustedAuthenticationConfigured = false)
    {
        var urls = configuration["urls"];
        var hostUrls = webHost.GetSetting(WebHostDefaults.ServerUrlsKey);
        var endpoints = configuration.GetSection("Kestrel:Endpoints").GetChildren().ToArray();
        var portsOnly = !string.IsNullOrWhiteSpace(configuration["http_ports"]) ||
                        !string.IsNullOrWhiteSpace(configuration["https_ports"]);

        if (!trustedAuthenticationConfigured)
        {
            if (portsOnly || endpoints.Any(endpoint => string.IsNullOrWhiteSpace(endpoint["Url"])))
            {
                throw new InvalidOperationException("Unsafe network binding is not allowed while authentication is disabled. Configure a loopback URL or a trusted authentication adapter.");
            }

            var configuredUrls = new List<string>();
            AddUrls(configuredUrls, urls);
            AddUrls(configuredUrls, hostUrls);
            configuredUrls.AddRange(endpoints.Select(endpoint => endpoint["Url"]!));

            if (configuredUrls.Any(url => !IsLoopbackUrl(url)))
            {
                throw new InvalidOperationException("Unsafe network binding is not allowed while authentication is disabled. Bind the API to localhost, 127.0.0.1, or ::1.");
            }

            if (configuredUrls.Count == 0)
            {
                webHost.UseUrls(DefaultLoopbackUrl);
            }
        }
    }

    private static void AddUrls(ICollection<string> configuredUrls, string? urls)
    {
        if (!string.IsNullOrWhiteSpace(urls))
        {
            foreach (var url in urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                configuredUrls.Add(url);
            }
        }
    }

    private static bool IsLoopbackUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        var host = uri.DnsSafeHost.Trim('[', ']');
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
    }
}
