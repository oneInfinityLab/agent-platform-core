using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace AgentPlatform.Api.Security;

public static class ApiNetworkBindingPolicy
{
    public const string DefaultLoopbackUrl = "http://127.0.0.1:5080";

    public static void ValidateAndConfigure(
        IWebHostBuilder webHost,
        IConfiguration configuration,
        IServiceCollection services)
    {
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
            throw new InvalidOperationException("Every configured Kestrel endpoint must declare a loopback URL.");
        }

        urls.AddRange(endpoints.Select(endpoint => endpoint["Url"]!));
        if (urls.Any(url => !IsLoopbackUrl(url)))
        {
            throw new InvalidOperationException("External network binding is disabled. Bind the API to localhost, 127.0.0.1, or ::1.");
        }

        if (urls.Count == 0) webHost.UseUrls(DefaultLoopbackUrl);

        // Install before all Kestrel configuration delegates so preconfigured Listen* calls
        // inherit the check. A post-configure guard rejects later attempts to replace it.
        services.AddSingleton<LoopbackKestrelOptionsGuard>();
        services.Insert(0, ServiceDescriptor.Singleton<IConfigureOptions<KestrelServerOptions>>(
            provider => provider.GetRequiredService<LoopbackKestrelOptionsGuard>()));
        services.AddSingleton<IPostConfigureOptions<KestrelServerOptions>>(
            provider => provider.GetRequiredService<LoopbackKestrelOptionsGuard>());
    }

    private sealed class LoopbackKestrelOptionsGuard : IConfigureOptions<KestrelServerOptions>, IPostConfigureOptions<KestrelServerOptions>
    {
        public void Configure(KestrelServerOptions options) =>
            options.ConfigureEndpointDefaults(ValidateListenOptions);

        public void PostConfigure(string? name, KestrelServerOptions options)
        {
            // Kestrel exposes ConfigureEndpointDefaults as a replacing setter. Its current
            // runtime does not expose the resulting delegate publicly, so verify it through
            // reflection and fail closed if the runtime shape changes or another caller replaced it.
            var property = typeof(KestrelServerOptions).GetProperty(
                "EndpointDefaults",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property is null || !Equals(property.GetValue(options), (Action<ListenOptions>)ValidateListenOptions))
            {
                throw new InvalidOperationException(
                    "The loopback-only endpoint guard cannot be verified or was replaced by programmatic Kestrel configuration.");
            }
        }

        private static void ValidateListenOptions(ListenOptions endpoint)
        {
            if (endpoint.IPEndPoint is { } ipEndPoint && IPAddress.IsLoopback(ipEndPoint.Address)) return;

            throw new InvalidOperationException(
                "Milestone 1C requires every Kestrel listener to bind to an IP loopback address. External and non-IP listeners are not supported.");
        }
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
