using CvCare.Application.Export;
using CvCare.Domain.Tailoring;
using CvCare.Tests.Support;

namespace PaperBench;

/// <summary>Fixed synthetic inputs. No profile, credentials, provider or application storage.</summary>
internal static class Corpus
{
    public static IEnumerable<(string Name, CvDocument Document)> All()
    {
        foreach (Template template in TemplateCatalog.BuiltIn)
        {
            CvDocument cv = Editions.Create(Sample.Cv, template);
            yield return (template.Name + "-short", cv);
            foreach (PaperSize size in Enum.GetValues<PaperSize>())
            {
                CvDocument longer = cv with
                {
                    Style = cv.Style with { Size = size },
                    Header = [new Paragraph(Ink.Name, "Zoë García-Łukasz"), .. cv.Header.Skip(1)],
                    Sections = [.. cv.Sections.Select(section => section.Title == "Experience"
                        ? section with { Items = [.. Enumerable.Range(0, 5).Select(Role)] } : section)],
                };

                yield return (template.Name + "-" + size, longer);
            }
        }

        foreach (Alignment alignment in Enum.GetValues<Alignment>())
        {
            CvDocument cv = Editions.Create(Sample.Cv, PaperStyle.Modern with { Alignment = alignment });
            yield return ("Edge-" + alignment, cv with
            {
                Sections = [.. cv.Sections, new PaperSection("Publications", false, [new PaperItem([
                    new Paragraph(Ink.Body, "Café • São Paulo – €52,000 • München • Αθήνα • Київ • résumé"),
                    new Paragraph(Ink.Body, "https://example.org/" + new string('a', 160)),
                    new Paragraph(Ink.Bullet, "Implemented efficient office workflows for offline file processing. " +
                        "Verified data with 30 engineers in three offices, reducing overflow by 15%."),
                ])])],
            });
        }
    }

    private static PaperItem Role(int i) => new([
        new Paragraph(Ink.Title, $"Platform developer, Example {i + 1}"),
        new Paragraph(Ink.Detail, $"London · {2023 - 2 * i} – {2025 - 2 * i}"),
        new Paragraph(Ink.Bullet, "Moved 12 account services to Kubernetes and cut deployment time by 40% " +
            "by replacing manual configuration with repeatable integration tests."),
        new Paragraph(Ink.Bullet, "Built a Go API that reconciled 2 million payments per day and handled retries " +
            "without issuing duplicate transactions."),
        new Paragraph(Ink.Bullet, "Reduced the median response time from 410 ms to 75 ms for Node.js clients " +
            "by caching common account queries and tuning PostgreSQL indexes."),
        new Paragraph(Ink.Bullet, "Trained six engineers to investigate failed transactions and documented " +
            "recovery steps for the on-call rotation across three time zones."),
    ]);
}
