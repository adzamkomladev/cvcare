using System.Buffers.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CvCare.Infrastructure.SignIn;

/// <summary>Validate only OpenAI RS256 ID tokens, using the fixed issuer's current signing keys.</summary>
public static class Identity
{
    public static string? Validate(string token, string audience, string nonce, JsonElement keys, DateTimeOffset now)
    {
        if (token.Split('.') is not [var header, var payload, var signature])
        {
            return Reject("malformed ID token");
        }

        try
        {
            using JsonDocument head = JsonDocument.Parse(Base64Url.DecodeFromChars(header));
            if (head.RootElement.GetProperty("alg").GetString() != "RS256"
                || head.RootElement.GetProperty("kid").GetString() is not { Length: > 0 } id)
            {
                return Reject("invalid signing header");
            }

            JsonElement key = keys.GetProperty("keys").EnumerateArray().FirstOrDefault(k =>
                k.GetProperty("kid").GetString() == id && k.GetProperty("kty").GetString() == "RSA");
            if (key.ValueKind == JsonValueKind.Undefined)
            {
                return Reject("unknown signing key");
            }

            using RSA rsa = RSA.Create(new RSAParameters
            {
                Modulus = Base64Url.DecodeFromChars(key.GetProperty("n").GetString()),
                Exponent = Base64Url.DecodeFromChars(key.GetProperty("e").GetString()),
            });
            if (!rsa.VerifyData(Encoding.ASCII.GetBytes($"{header}.{payload}"), Base64Url.DecodeFromChars(signature),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            {
                return Reject("invalid signature");
            }

            using JsonDocument claims = JsonDocument.Parse(Base64Url.DecodeFromChars(payload));
            JsonElement body = claims.RootElement;
            long time = now.ToUnixTimeSeconds();
            if (body.GetProperty("iss").GetString() != "https://auth.openai.com")
            {
                return Reject("unexpected issuer");
            }

            if (!ForClient(body, audience))
            {
                return Reject("invalid audience or authorized party");
            }

            if (body.GetProperty("exp").GetInt64() <= time
                || (body.TryGetProperty("nbf", out JsonElement start) && start.GetInt64() > time))
            {
                return Reject("expired or not yet valid");
            }

            if (!body.TryGetProperty("nonce", out JsonElement sent) || sent.GetString() != nonce)
            {
                return Reject("missing or mismatched nonce");
            }

            string? subject = body.GetProperty("sub").GetString();
            return string.IsNullOrWhiteSpace(subject) ? Reject("empty subject") : subject;
        }
        catch (Exception e) when (e is JsonException or CryptographicException or FormatException
            or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            return Reject("malformed ID token or signing key");
        }
    }

    private static bool ForClient(JsonElement claims, string client)
    {
        bool hasParty = claims.TryGetProperty("azp", out JsonElement party);
        if (hasParty && (party.ValueKind != JsonValueKind.String || !party.ValueEquals(client)))
        {
            return false;
        }

        JsonElement audience = claims.GetProperty("aud");
        if (audience.ValueKind == JsonValueKind.String)
        {
            return audience.ValueEquals(client);
        }

        // A token for several audiences must also name this client as the authorized party.
        if (audience.ValueKind != JsonValueKind.Array || (audience.GetArrayLength() > 1 && !hasParty))
        {
            return false;
        }

        bool found = false;
        foreach (JsonElement item in audience.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                return false;
            }

            found |= item.ValueEquals(client);
        }

        return found;
    }

    private static string? Reject(string reason)
    {
        // Only fixed descriptions belong in debug output. Never include tokens or claim values.
        Debug.WriteLine($"CvCare ChatGPT sign-in failed: {reason}.");
        return null;
    }
}

internal sealed record Session(string Client, string Subject, string Access, string Refresh, DateTimeOffset Expires);
internal sealed record Grant(string? AccessToken, string? RefreshToken, string? IdToken, string? Scope, int ExpiresIn);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Session))]
[JsonSerializable(typeof(Grant))]
internal sealed partial class AuthJson : JsonSerializerContext;
