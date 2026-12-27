using CvCare.Application.Export;
using CvCare.Tests.Support;

namespace CvCare.Tests.Application;

public sealed class MarkdownTests
{
    [Fact]
    public void A_cv_is_written_out_without_its_working() => Assert.Equal(
        """
        # Ada Example

        Backend engineer

        ada@example.com  ·  Leeds

        ## Summary

        Moves services to Kubernetes

        ## Experience

        ### Backend engineer, Acme

        Mar 2021 – Present  ·  Leeds

        - Built a billing API in C# that handles 2 million requests a day

        ## Education

        ### BSc Computing

        Leeds University

        ## Skills

        Go, Kubernetes

        """.ReplaceLineEndings("\n"),
        Editions.Markdown(Sample.Cv));
}
