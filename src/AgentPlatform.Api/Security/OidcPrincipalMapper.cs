using System.Security.Claims;

namespace AgentPlatform.Api.Security;

/// <summary>Maps a framework-validated JWT principal to the provider-neutral application identity.</summary>
public sealed class OidcPrincipalMapper(OidcAuthenticationSettings settings)
{
    public const string ApplicationPermissionClaimType = "agent_platform_permission";

    public ValidatedIdentityData? Map(ClaimsPrincipal? principal, string validatedIssuer)
    {
        if (principal?.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated ||
            !string.Equals(validatedIssuer, settings.Issuer, StringComparison.Ordinal)) return null;

        var subjects = principal.FindAll(settings.SubjectClaimType).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (subjects.Length != 1 || string.IsNullOrWhiteSpace(subjects[0])) return null;

        var tenants = principal.FindAll(settings.TenantClaimType).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (tenants.Length > 1 || tenants.Any(string.IsNullOrWhiteSpace)) return null;
        var tenant = tenants.SingleOrDefault();

        var permissions = principal.FindAll(settings.PermissionClaimType)
            .Select(claim => claim.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Where(settings.PermissionMap.ContainsKey)
            .Select(value => settings.PermissionMap[value])
            .ToHashSet(StringComparer.Ordinal);

        foreach (var permission in permissions)
        {
            identity.AddClaim(new Claim(ApplicationPermissionClaimType, permission, ClaimValueTypes.String, settings.Issuer));
        }

        // Length-prefixing makes the provider-neutral identity key unambiguous even if a claim
        // value contains punctuation used by common concatenation formats.
        var subject = subjects[0];
        var identityKey = $"{settings.Issuer.Length}:{settings.Issuer}{subject.Length}:{subject}";
        return new ValidatedIdentityData(identityKey, permissions, tenant, settings.Issuer, subject);
    }
}
