using System.Text.Json;
using CvCare.Application.Ai;
using CvCare.Infrastructure.Anthropic;
using CvCare.Infrastructure.Chat;
using CvCare.Infrastructure.SignIn;
using CvCare.Tests.Support;

namespace CvCare.Tests.Infrastructure;

public sealed class PictureRequestTests
{
    private static readonly string Encoded = Convert.ToBase64String(SamplePicture.Header());

    private static readonly ModelRequest Request =
        new("Read it.", "One picture.", """{"type":"object"}""", Effort.Low) { Pictures = [SamplePicture.Png()] };

    [Fact]
    public async Task Claude_gets_the_picture_before_the_words()
    {
        JsonElement content = (await SentAsync(http =>
            new AnthropicModel(http, new FakeKeys("key"), new AnthropicOptions(), TimeProvider.System)))
            .GetProperty("messages")[0].GetProperty("content");

        JsonElement source = content[0].GetProperty("source");
        Assert.Equal("image", content[0].GetProperty("type").GetString());
        Assert.Equal("base64", source.GetProperty("type").GetString());
        Assert.Equal("image/png", source.GetProperty("media_type").GetString());
        Assert.Equal(Encoded, source.GetProperty("data").GetString());
        Assert.Equal("One picture.", content[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_chat_completions_server_gets_a_data_address()
    {
        JsonElement content = (await SentAsync(http => new ChatModel(new CompletionsClient(
            http, new Uri("https://example.test/v1/chat/completions"), new FakeKeys("key"), true), "model")))
            .GetProperty("messages")[1].GetProperty("content");

        Assert.Equal($"data:image/png;base64,{Encoded}", content[0].GetProperty("image_url").GetProperty("url").GetString());
        Assert.Equal("One picture.", content[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_signed_in_account_gets_it_as_an_input_image()
    {
        JsonElement content = (await SentAsync(http => new ResponsesModel(http, _ => Task.FromResult<string?>("key"), "model")))
            .GetProperty("input")[0].GetProperty("content");

        Assert.Equal("input_image", content[0].GetProperty("type").GetString());
        Assert.Equal($"data:image/png;base64,{Encoded}", content[0].GetProperty("image_url").GetString());
        Assert.Equal("input_text", content[1].GetProperty("type").GetString());
    }

    [Theory]
    [InlineData(3072)]
    [InlineData(6151)]
    public void Picture_chunks_preserve_binary_data_and_text_order(int length)
    {
        byte[] bytes = new byte[length];
        new Random(53).NextBytes(bytes);
        SamplePicture.Header().CopyTo(bytes, 0);
        Assert.True(Picture.From(bytes) is Picture);
        if (Picture.From(bytes) is Picture picture)
        {
            var content = MessageContent.Of(Request with { Pictures = [picture, SamplePicture.Png()] });
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(new Input("user", content), ResponseJson.Default.Input);
            JsonElement parts = JsonElement.Parse(json).GetProperty("content");
            Assert.Equal($"data:image/png;base64,{Convert.ToBase64String(bytes)}", parts[0].GetProperty("image_url").GetString());
            Assert.Equal("input_text", parts[2].GetProperty("type").GetString());
        }
    }

    private static async Task<JsonElement> SentAsync(Func<HttpClient, ILanguageModel> connect)
    {
        FakeAnthropic server = new(() => FakeAnthropic.Stream("{}"));
        using HttpClient http = new(server);
        await connect(http).AskAsync(Request, TestContext.Current.CancellationToken);
        return JsonElement.Parse(Assert.Single(server.Sent).Body);
    }
}
