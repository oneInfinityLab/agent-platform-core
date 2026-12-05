using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AgentPlatform.Api.Security;

/// <summary>
/// Checks subject presence and duplicate configured singular claim names in the original payload
/// after JwtBearer has completed standard cryptographic and lifetime validation.
/// This does not validate JWTs.
/// </summary>
internal static class JwtPayloadClaimIntegrity
{
    public static bool IsValid(SecurityToken? validatedToken, string subjectClaimType, string? tenantClaimType)
    {
        if (validatedToken is not JsonWebToken jsonWebToken ||
            string.IsNullOrEmpty(jsonWebToken.EncodedPayload))
        {
            return false;
        }

        return IsPayloadValid(jsonWebToken.EncodedPayload, subjectClaimType, tenantClaimType);
    }

    internal static bool IsPayloadValid(string? encodedPayload, string subjectClaimType, string? tenantClaimType)
    {
        if (string.IsNullOrWhiteSpace(encodedPayload) || string.IsNullOrWhiteSpace(subjectClaimType)) return false;

        var singularClaimTypes = new HashSet<string>(StringComparer.Ordinal) { subjectClaimType };
        if (!string.IsNullOrWhiteSpace(tenantClaimType)) singularClaimTypes.Add(tenantClaimType);

        try
        {
            var payload = Base64UrlEncoder.DecodeBytes(encodedPayload);
            var reader = new Utf8JsonReader(payload, new JsonReaderOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 64
            });

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return false;

            var observedValues = new Dictionary<string, string>(StringComparer.Ordinal);
            var hasSubject = false;
            var objectEnded = false;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    objectEnded = true;
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName) return false;

                var claimType = reader.GetString();
                if (claimType is null || !reader.Read()) return false;

                if (!singularClaimTypes.Contains(claimType))
                {
                    // Skip complete nested values so nested properties are not mistaken for JWT claims.
                    reader.Skip();
                    continue;
                }

                if (reader.TokenType != JsonTokenType.String) return false;
                var claimValue = reader.GetString();
                if (string.IsNullOrWhiteSpace(claimValue)) return false;

                if (string.Equals(claimType, subjectClaimType, StringComparison.Ordinal)) hasSubject = true;

                if (observedValues.TryGetValue(claimType, out var previousValue) &&
                    !string.Equals(previousValue, claimValue, StringComparison.Ordinal))
                {
                    return false;
                }

                observedValues[claimType] = claimValue;
            }

            return objectEnded && hasSubject && !reader.Read();
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException or JsonException)
        {
            // The original payload is already cryptographically validated, but ambiguity or parse failure still fails authentication.
            return false;
        }
    }
}
