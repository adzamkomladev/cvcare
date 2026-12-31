using CvCare.Application.Ports;
using CvCare.Infrastructure.Import;

namespace CvCare.Tests.Infrastructure;

public sealed class VacancyTests
{
    [Fact]
    public void Structured_pay_and_region_are_separate_from_text_for_tailoring()
    {
        const string html = """
            <script type="application/ld+json">
            {"@type":"JobPosting","description":"Build APIs.","jobLocationType":"TELECOMMUTE",
             "employmentType":"FULL_TIME","applicantLocationRequirements":{"name":"Ghana"},
             "baseSalary":{"currency":"USD","value":{"minValue":60000,"maxValue":80000,"unitText":"YEAR"}}}
            </script>
            """;
        Assert.Equal("Build APIs.", AdvertReader.Extract(html));
        Assert.Equal(["Remote", "FULL-TIME", "Eligible location: Ghana", "Base salary · USD 60000–80000/YEAR"], AdvertReader.Details(html));
    }

    [Fact]
    public void Job_metadata_provides_a_local_reference_location_and_date_only_deadline()
    {
        string text = AdvertReader.Extract("""
            <script type="application/ld+json">
            {"@type":"JobPosting","description":"Write Go.","identifier":{"value":"AB-456"},
             "jobLocation":{"address":{"addressLocality":"Leeds"}},"validThrough":"2027-12-20"}
            </script>
            """);
        Assert.Equal("Write Go.\nJob reference: AB-456\nLocation: Leeds\nCloses 2027-12-20", text);
    }

    [Fact]
    public void A_single_structured_vacancy_excludes_menu_items_and_marks_up_the_job_for_offline_matching()
    {
        string text = AdvertReader.Extract("""
            <head>
              <script nonce="id" type="application/ld+json">
                {"@graph":[{"@type":"Organization"},{"@type":["JobPosting"],"title":"Backend Engineer",
                  "hiringOrganization":{"name":"Example &amp; Co"},
                  "description":"<p>Write Go.</p><ul><li>Build APIs.</li></ul>"}]}
              </script>
            </head><nav>Other jobs</nav><script>doSomething()</script><div>Cookie notice</div>
            """);
        Assert.Equal("Backend Engineer at Example & Co\nWrite Go.\nBuild APIs.", text);
    }

    [Fact]
    public void Conflicting_listings_require_the_user_to_paste_one_job()
    {
        string text = AdvertReader.Extract("""
            <script type='application/ld+json'>
            [{"@type":"JobPosting","description":"Go engineer"},
             {"@type":"JobPosting","description":"Art director"}]
            </script><p>Come work with us</p>
            """);
        Assert.Empty(text);
    }

    [Theory]
    [InlineData("broken")]
    [InlineData("""{"@type":"Person","description":"Other text"}""")]
    [InlineData("""{"@type":"JobPosting","description":{}}""")]
    [InlineData("""{"@type":"JobPosting","description":"\ud800"}""")]
    public void Malformed_or_unrelated_metadata_uses_visible_text(string data)
    {
        string html = $"<script type='application/ld+json'>{data}</script><p>Work with Go</p>";
        Assert.Equal("Work with Go", AdvertReader.Extract(html));
    }

    [Theory]
    [InlineData("http://example.org/jobs")]
    [InlineData("https://127.0.0.1/jobs")]
    [InlineData("https://user@example.org/jobs")]
    [InlineData("https://example.org:8443/jobs")]
    public async Task Only_standard_public_https_links_can_be_fetched(string link)
    {
        var result = await new AdvertReader().FetchAsync(link, TestContext.Current.CancellationToken);
        Assert.True(result is ReadFailure("Use a public HTTPS job link or paste the advert."));
    }
}
