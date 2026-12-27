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
    [Fact]
    public void Login_is_bound_to_a_signature_client_nonce_and_expiry()
    {
        using RSA rsa = RSA.Create(2048);
        RSAParameters key = rsa.ExportParameters(false);
        using JsonDocument keys = JsonDocument.Parse($$$"""
            {"keys":[{"kty":"RSA","kid":"local","n":"{{{Base64Url.EncodeToString(key.Modulus!)}}}",
              "e":"{{{Base64Url.EncodeToString(key.Exponent!)}}}"}]}
            """);
        string header = Base64Url.EncodeToString("""{"alg":"RS256","kid":"local"}"""u8);
        string payload = Base64Url.EncodeToString("""
            {"sub":"user","aud":"client","nonce":"once","iss":"https://auth.openai.com","exp":999}
            """u8);
        string body = $"{header}.{payload}";
        string signature = Base64Url.EncodeToString(rsa.SignData(Encoding.ASCII.GetBytes(body),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        string token = $"{body}.{signature}";
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        Assert.Equal("user", Identity.Validate(token, "client", "once", keys.RootElement, now));
        Assert.Null(Identity.Validate(token, "other", "once", keys.RootElement, now));
        Assert.Null(Identity.Validate(token, "client", "other", keys.RootElement, now));
        Assert.Null(Identity.Validate(token, "client", "once", keys.RootElement, now.AddHours(1)));
        Assert.Null(Identity.Validate(token + "a", "client", "once", keys.RootElement, now));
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
