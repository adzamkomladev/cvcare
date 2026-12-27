namespace CvCare.Desktop.Applications;

/// <summary>The advert a CV was tailored to, to read beside that CV.</summary>
internal sealed class JobAdvert : View
{
    public string Words { get; set; } = "";

    protected override void Render()
    {
        Text("As it was when you tailored this CV.").Small().Muted().Wrap();
        Text(Words).Wrap().LineHeight(1.5f);
    }
}
