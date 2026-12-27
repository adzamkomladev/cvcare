using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Infrastructure.SignIn;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class SignInTests
{
    [Theory]
    [InlineData("\"client\"")]
    [InlineData("""["client"]""")]
    [InlineData("""["other","client"]""", "client")]
    public void Login_is_bound_to_a_signature_client_nonce_and_expiry(string audience, string? party = null)
    {
        var (token, keys) = SignedToken(audience, party);
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        Assert.Equal("user", Identity.Validate(token, "client", "once", keys, now));
        Assert.Null(Identity.Validate(token, "other", "once", keys, now));
        Assert.Null(Identity.Validate(token, "client", "other", keys, now));
        Assert.Null(Identity.Validate(token, "client", "once", keys, now.AddHours(1)));
        Assert.Null(Identity.Validate(token + "a", "client", "once", keys, now));
    }

    [Theory]
    [InlineData("""["other"]""")]
    [InlineData("""["other"]""", "client")]
    [InlineData("""["client","other"]""")]
    [InlineData("""["client","other"]""", "other")]
    [InlineData("""["client",42]""", "client")]
    [InlineData("""["client"]""", "other")]
    [InlineData("\"client\"", "other")]
    [InlineData("[]")]
    [InlineData("null")]
    public void A_signed_token_must_identify_this_client_unambiguously(string audience, string? party = null)
    {
        var (token, keys) = SignedToken(audience, party);
        Assert.Null(Identity.Validate(token, "client", "once", keys, DateTimeOffset.UnixEpoch));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_signed_token_requires_an_account_identity(string subject)
    {
        var (token, keys) = SignedToken("""["client"]""", null, subject);
        Assert.Null(Identity.Validate(token, "client", "once", keys, DateTimeOffset.UnixEpoch));
    }

    private static (string Token, JsonElement Keys) SignedToken(string audience, string? party, string subject = "user")
    {
        using RSA rsa = RSA.Create(2048);
        RSAParameters key = rsa.ExportParameters(false);
        JsonElement keys = JsonElement.Parse($$$"""
            {"keys":[{"kty":"RSA","kid":"local","n":"{{{Base64Url.EncodeToString(key.Modulus!)}}}",
              "e":"{{{Base64Url.EncodeToString(key.Exponent!)}}}"}]}
            """);
        string header = Base64Url.EncodeToString("""{"alg":"RS256","kid":"local"}"""u8);
        string azp = party is null ? "" : $",\"azp\":\"{party}\"";
        string payload = Base64Url.EncodeToString(Encoding.UTF8.GetBytes($$"""
            {"sub":"{{subject}}","aud":{{audience}}{{azp}},"nonce":"once","iss":"https://auth.openai.com","exp":999}
            """));
        string body = $"{header}.{payload}";
        string signature = Base64Url.EncodeToString(rsa.SignData(Encoding.ASCII.GetBytes(body),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        return ($"{body}.{signature}", keys);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Responses_accepts_a_chosen_effort_or_omits_the_option_for_auto(bool automatic)
    {
        FakeAnthropic server = new(() => FakeAnthropic.Events("""{"type":"response.failed"}"""));
        using HttpClient http = new(server);
        ResponsesModel model = new(http, _ => Task.FromResult<string?>("sample"), "test");
        await model.AskAsync(new ModelRequest("trusted", "advert", "{}", Effort.High, automatic),
            TestContext.Current.CancellationToken);
        JsonElement body = JsonElement.Parse(Assert.Single(server.Sent).Body);
        Assert.Equal(!automatic, body.TryGetProperty("reasoning", out JsonElement reasoning));
        if (!automatic)
        {
            Assert.Equal("high", reasoning.GetProperty("effort").GetString());
        }
    }

    [Theory]
    [InlineData("response.completed", true)]
    [InlineData("response.failed", false)]
    [InlineData("response.incomplete", false)]
    [InlineData("response.refusal.delta", false)]
    [InlineData("response.in_progress", false)]
    public async Task Only_a_completed_response_can_reach_the_pipeline(string terminal, bool success)
    {
        FakeAnthropic server = new(() => FakeAnthropic.Events(
            """{"type":"response.output_text.delta","delta":"{}"}""", $$"""{"type":"{{terminal}}"}"""));
        using HttpClient http = new(server);
        ResponsesModel model = new(http, _ => Task.FromResult<string?>("sample"), "test");
        ModelReply reply = await model.AskAsync(new ModelRequest("trusted", "advert", "{}", Effort.Low),
            TestContext.Current.CancellationToken);
        Assert.Equal(success, reply is ModelAnswer("{}"));
        string body = Assert.Single(server.Sent).Body;
        Assert.Contains("\"store\":false", body);
        Assert.Contains("\"stream\":true", body);
        Assert.DoesNotContain("sample", body);
    }
}
