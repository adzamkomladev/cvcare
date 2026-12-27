using System.Buffers.Text;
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
            return null;
        }

        try
        {
            using JsonDocument head = JsonDocument.Parse(Base64Url.DecodeFromChars(header));
            if (head.RootElement.GetProperty("alg").GetString() != "RS256"
                || head.RootElement.GetProperty("kid").GetString() is not { Length: > 0 } id)
            {
                return null;
            }

            JsonElement key = keys.GetProperty("keys").EnumerateArray().First(k =>
                k.GetProperty("kid").GetString() == id && k.GetProperty("kty").GetString() == "RSA");
            using RSA rsa = RSA.Create(new RSAParameters
            {
                Modulus = Base64Url.DecodeFromChars(key.GetProperty("n").GetString()),
                Exponent = Base64Url.DecodeFromChars(key.GetProperty("e").GetString()),
            });
            if (!rsa.VerifyData(Encoding.ASCII.GetBytes($"{header}.{payload}"), Base64Url.DecodeFromChars(signature),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            {
                return null;
            }

            using JsonDocument claims = JsonDocument.Parse(Base64Url.DecodeFromChars(payload));
            JsonElement body = claims.RootElement;
            long time = now.ToUnixTimeSeconds();
            return body.GetProperty("iss").GetString() == "https://auth.openai.com"
                && body.GetProperty("aud").GetString() == audience
                && body.GetProperty("exp").GetInt64() > time
                && (!body.TryGetProperty("nbf", out JsonElement start) || start.GetInt64() <= time)
                && body.GetProperty("nonce").GetString() == nonce
                ? body.GetProperty("sub").GetString() : null;
        }
        catch (Exception e) when (e is JsonException or CryptographicException or FormatException
            or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}

internal sealed record Session(string Client, string Subject, string Access, string Refresh, DateTimeOffset Expires);
internal sealed record Grant(string? AccessToken, string? RefreshToken, string? IdToken, string? Scope, int ExpiresIn);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Session))]
[JsonSerializable(typeof(Grant))]
internal sealed partial class AuthJson : JsonSerializerContext;
