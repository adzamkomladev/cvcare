using CvCare.Application.Ai;
using CvCare.Application.Import;
using CvCare.Application.Ports;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class PictureTests
{
    [Fact]
    public async Task An_advert_is_read_out_of_its_screenshots()
    {
        ScriptedModel model = ScriptedModel.Working();

        ReadResult result = await AdvertPictures.ReadAsync([SamplePicture.Png()], model, TestContext.Current.CancellationToken);

        Assert.True(result is SourceText source && source.Text.StartsWith("Platform engineer", StringComparison.Ordinal));
        Assert.Equal("image/png", Assert.Single(Assert.Single(model.Requests).Pictures).MediaType);
    }

    [Fact]
    public async Task A_picture_without_words_is_not_an_advert()
    {
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.ReadPictures, """{"lines":[" "]}""");

        Assert.True(await AdvertPictures.ReadAsync([SamplePicture.Png()], model, TestContext.Current.CancellationToken) is ReadFailure);
    }

    [Fact]
    public async Task A_long_advert_is_read_whole()
    {
        string line = new('a', 200);
        string lines = string.Join(',', Enumerable.Repeat($"\"{line}\"", 50));
        ScriptedModel model = new ScriptedModel().On(ScriptedModel.ReadPictures, $$"""{"lines":[{{lines}}]}""");

        ReadResult result = await AdvertPictures.ReadAsync([SamplePicture.Png()], model, TestContext.Current.CancellationToken);

        Assert.True(result is SourceText source && source.Text.Length > 10_000);
    }

    [Fact]
    public async Task Too_many_screenshots_are_refused_before_anything_is_sent()
    {
        ScriptedModel model = ScriptedModel.Working();
        Picture[] many = [.. Enumerable.Repeat(SamplePicture.Png(), AdvertPictures.Most + 1)];

        Assert.True(await AdvertPictures.ReadAsync(many, model, TestContext.Current.CancellationToken) is ReadFailure);
        Assert.Empty(model.Requests);
    }

    [Theory]
    [InlineData(800, 9000)]
    [InlineData(9000, 800)]
    public void A_picture_longer_than_providers_take_is_refused_before_it_is_sent(int width, int height) =>
        Assert.True(Picture.From(SamplePicture.Header(width, height)) is PictureProblem);

    [Fact]
    public void Only_real_pictures_of_a_reasonable_size_are_sent()
    {
        Assert.True(Picture.From("not a picture"u8.ToArray()) is PictureProblem);
        Assert.True(Picture.From(new byte[Picture.MaxBytes + 1]) is PictureProblem);
        Assert.True(Picture.From(SamplePicture.Header().AsMemory(0, 20)) is PictureProblem);
        Assert.True(Picture.From(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }) is PictureProblem);
    }

    [Theory]
    [InlineData("image/jpeg", "FFD8FFE000044A46FFC0000B0800320064010111", true)]
    [InlineData("image/jpeg", "FFD8FFE000044A46FFC0000B0800322710010111", false)]
    [InlineData("image/gif", "47494638396164003200", true)]
    [InlineData("image/gif", "47494638396110273200", false)]
    [InlineData("image/webp", "524946460000000057454250565038580A000000000000006300003100000000", true)]
    [InlineData("image/webp", "524946460000000057454250565038580A000000000000000F27003100000000", false)]
    public void Every_kind_is_measured(string type, string file, bool fits) =>
        Assert.Equal(fits, Picture.From(Convert.FromHexString(file)) is Picture picture && picture.MediaType == type);
}
