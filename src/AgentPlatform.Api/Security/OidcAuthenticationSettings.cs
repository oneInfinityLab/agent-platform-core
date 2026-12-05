using System.Collections.Frozen;

namespace AgentPlatform.Api.Security;

/// <summary>Validated immutable authentication settings copied once during application startup.</summary>
public sealed class OidcAuthenticationSettings
{
    private OidcAuthenticationSettings(
        string issuer,
        string audience,
        string subjectClaimType,
        string tenantClaimType,
        string permissionClaimType,
        IReadOnlyDictionary<string, string> permissionMap)
    {
        Issuer = issuer;
        Audience = audience;
        SubjectClaimType = subjectClaimType;
        TenantClaimType = tenantClaimType;
        PermissionClaimType = permissionClaimType;
        PermissionMap = permissionMap.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public string Issuer { get; }
    public string Audience { get; }
    public string SubjectClaimType { get; }
    public string TenantClaimType { get; }
    public string PermissionClaimType { get; }
    public IReadOnlyDictionary<string, string> PermissionMap { get; }

    private static Dictionary<string, string> ReadPermissionMap(IConfigurationSection section)
    {
        var permissionMap = new Dictionary<string, string>(StringComparer.Ordinal);
        AddPermissionMapChildren(section, null, permissionMap);
        return permissionMap;
    }

    private static void AddPermissionMapChildren(
        IConfigurationSection section,
        string? prefix,
        IDictionary<string, string> permissionMap)
    {
        foreach (var child in section.GetChildren())
        {
            var key = prefix is null ? child.Key : $"{prefix}:{child.Key}";
            var descendants = child.GetChildren().Any();
            if (child.Value is not null)
            {
                if (descendants || !permissionMap.TryAdd(key, child.Value))
                    throw new InvalidOperationException("PermissionMap contains ambiguous entries.");
                continue;
            }

            AddPermissionMapChildren(child, key, permissionMap);
        }
    }

    public static OidcAuthenticationSettings? Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("Authentication:Oidc");
        if (!section.Exists()) return null;

        var issuer = section["Issuer"];
        var audience = section["Audience"];
        var subjectClaimType = section["SubjectClaimType"];
        var tenantClaimType = section["TenantClaimType"];
        var permissionClaimType = section["PermissionClaimType"];
        var permissionMap = ReadPermissionMap(section.GetSection("PermissionMap"));

        if (string.IsNullOrWhiteSpace(issuer) ||
            issuer != issuer.Trim() ||
            issuer.Any(char.IsWhiteSpace) ||
            !Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri) ||
            issuerUri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(issuerUri.UserInfo) ||
            !string.IsNullOrEmpty(issuerUri.Query) ||
            !string.IsNullOrEmpty(issuerUri.Fragment))
        {
            throw new InvalidOperationException("Authentication:Oidc:Issuer must be a fixed HTTPS issuer URI.");
        }

        if (string.IsNullOrWhiteSpace(audience) || audience.Any(char.IsWhiteSpace))
            throw new InvalidOperationException("Authentication:Oidc:Audience must be a single non-empty audience value.");

        var claimTypes = new[] { subjectClaimType, tenantClaimType, permissionClaimType };
        if (claimTypes.Any(string.IsNullOrWhiteSpace) || claimTypes.Distinct(StringComparer.Ordinal).Count() != claimTypes.Length)
            throw new InvalidOperationException("Subject, tenant, and permission claim types must be explicit, non-empty, and distinct.");

        var supportedPermissions = new HashSet<string>(StringComparer.Ordinal)
        {
            "agent:respond",
            "agent:user",
            "agent:admin"
        };
        if (permissionMap.Count == 0 || permissionMap.Any(entry =>
                string.IsNullOrWhiteSpace(entry.Key) ||
                !supportedPermissions.Contains(entry.Value)))
        {
            throw new InvalidOperationException("PermissionMap must explicitly map exact issuer claim values to supported application permissions.");
        }

        return new OidcAuthenticationSettings(
            issuer,
            audience,
            subjectClaimType!,
            tenantClaimType!,
            permissionClaimType!,
            permissionMap);
    }
}
