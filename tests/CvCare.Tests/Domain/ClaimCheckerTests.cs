using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Profiles;
using CvCare.Tests.Support;

namespace CvCare.Tests.Domain;

public sealed class ClaimCheckerTests
{
    [Fact]
    public void A_reordered_pair_keeps_its_own_percentages()
    {
        Achievement fact = Sample.Migration with { Text = "Reduced latency by 20% and costs by 5%." };
        var profile = Sample.Profile with { Roles = [Sample.Acme with { Achievements = [fact] }] };
        ClaimChecker checker = new(FactBook.From(profile), []);
        Assert.True(checker.Check(new Claim("Reduced costs by 5% and latency by 20%.", [fact.Id])) is Supported);
    }

    private readonly ClaimChecker _checker = new(FactBook.From(Sample.Profile), Sample.Requirements);

    [Theory]
    [InlineData("Cut deploy time by 40% by helping move 12 services to Kubernetes", "a1")]
    [InlineData("Cut deploy time by 40 percent across twelve services", "a1")]
    [InlineData("Built a C# billing API serving 2,000,000 requests a day", "a2")]
    [InlineData("Built a billing API serving 2m daily requests", "a2")]
    [InlineData("Built billing APIs and moved 12 services to Kubernetes", "a1", "a2")]
    [InlineData("Reduced deploy time by 40% through a 12-service Kubernetes migration", "a1")]
    [InlineData("Helped move a dozen services to Kubernetes", "a1")]
    [InlineData("Managed a five-person support desk", "b1")]
    [InlineData("At Acme since 2021, built a billing API", "a2")]
    public void Wording_that_its_evidence_supports_passes(string text, params string[] facts) =>
        Assert.Empty(IssuesOf(text, facts));

    [Theory]
    [InlineData("Cut deploy time by 60%", "a1", "60%")]
    [InlineData("Moved 40 services to Kubernetes", "a1", "40")]
    [InlineData("Moved fifteen or 15 services to Kubernetes", "a1", "15")]
    [InlineData("Built an API that handles 2 billion requests a day", "a2", "2 billion")]
    [InlineData("Built an API that handles $2 million a day", "a2", "$2 million")]
    [InlineData("Cut deploy time by 40-60%", "a1", "60%")]
    [InlineData("Halved deploy time", "a1", "Halved")]
    [InlineData("Moved a million services to Kubernetes", "a1", "million")]
    public void A_number_the_evidence_lacks_is_refused(string text, string fact, string number) =>
        Assert.Contains(new UnsupportedNumber(number), IssuesOf(text, fact));

    [Theory]
    [InlineData("I have never used Rust in production", "Used Rust in production", false)]
    [InlineData("I haven’t used Terraform yet", "Used Terraform", false)]
    [InlineData("No experience with Rust", "Experience with Rust", false)]
    [InlineData("Never missed a deadline", "Never missed a deadline", true)]
    [InlineData("Not only wrote Rust but taught it", "Wrote Rust", true)]
    public void Evidence_that_denies_something_cannot_show_it(string fact, string claim, bool passes)
    {
        Achievement said = new(new FactId("x1"), fact);
        ClaimChecker checker = new(FactBook.From(Sample.Profile with { Roles = [Sample.Acme with { Achievements = [said] }] }), []);

        Assert.Equal(passes, checker.Check(new Claim(claim, [said.Id])) is Supported);
    }

    [Theory]
    [InlineData("Helped move services to Kubernetes on AWS", "a1", "AWS")]
    [InlineData("Built a billing API in Node.js", "a2", "Node.js")]
    [InlineData("Built a billing API on .NET", "a2", ".NET")]
    [InlineData("Built a billing API for Globex", "a2", "Globex")]
    [InlineData("Docker for the billing API", "a2", "Docker")]
    [InlineData("Built the billing API using java", "a2", "java")]
    [InlineData("Received awards for Kubernetes", "a1", "awards")]
    public void A_name_the_evidence_lacks_is_refused(string text, string fact, string term) =>
        Assert.Contains(new UnsupportedTerm(term), IssuesOf(text, fact));

    [Theory]
    [InlineData("Terraform and Kubernetes migrations across 12 services")]
    [InlineData("Helped move 12 services to Kubernetes with terraform")]
    public void What_the_advert_names_is_refused_wherever_and_however_it_is_written(string text) =>
        Assert.Contains(IssuesOf(text, "a1"), issue =>
            issue is UnsupportedTerm(var term) && term.Equals("Terraform", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("Led a move of 12 services to Kubernetes", "Led")]
    [InlineData("Drove the move of 12 services to Kubernetes", "Drove")]
    [InlineData("Helped move 12 services to Kubernetes as a senior engineer", "senior")]
    public void Helping_does_not_become_leading(string text, string word) =>
        Assert.Contains(new InflatedOwnership(word), IssuesOf(text, "a1"));

    [Fact]
    public void Managing_may_be_called_leading() =>
        Assert.Empty(IssuesOf("Led a support desk of five people", "b1"));

    [Fact]
    public void A_claim_that_cites_nothing_is_refused() =>
        Assert.Contains(new NoEvidence(), IssuesOf("Works well with others"));

    [Fact]
    public void A_fact_that_does_not_exist_is_refused() =>
        Assert.Contains(new UnknownFact(new FactId("zz")), IssuesOf("Built a billing API", "a2", "zz"));

    [Fact]
    public void What_was_done_in_one_role_cannot_stand_under_another()
    {
        Claim claim = new("Managed five people", [Sample.Support.Id]);

        ClaimVerdict verdict = _checker.Check(claim, Sample.Acme);

        Assert.True(verdict is Unsupported(var issues) && issues.Contains(new EvidenceFromElsewhere(Sample.Support.Text)));
    }

    private IReadOnlyList<ClaimIssue> IssuesOf(string text, params string[] facts) =>
        _checker.Check(new Claim(text, [.. facts.Select(FactId.From)])) switch
        {
            Supported => [],
            Unsupported(var issues) => issues,
        };
}
