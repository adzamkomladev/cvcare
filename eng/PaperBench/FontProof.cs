using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;
using CvCare.Infrastructure.Import;
using CvCare.Infrastructure.Paper;

namespace PaperBench;

internal static class FontProof
{
    public static async Task<int> RunAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        string[] samples = ["Zoë García · Accra • ɛ ɔ ŋ", "Email ✉ Mobile 📱 Phone ☎", "Developer 😀 🚀 💻",
            "林美玲", "東京 日本語", "أحمد علي", "שלום עולם", "नमस्ते दुनिया", "Backend engineer 王明 SDK",
            "Profile 👩‍💻", "Dvořák — सुमित — 2026", "Работа в Києві"];
        Paper paper = new();
        List<PaperItem> items = [];
        int matches = 0;
        foreach ((int index, string label) in samples.Index())
        {
            CvDocument document = new([new Paragraph(Ink.Name, label)], [], PaperStyle.Classic);
            string file = Path.Combine(folder, $"test-{index}.pdf");
            var plan = paper.Plan(document);
            if (plan.ExportProblem is not null)
            {
                Console.WriteLine($"{index} {label} {plan.ExportProblem}");
                continue;
            }

            await paper.ExportAsync(document, file, CancellationToken.None);
            ReadResult result = await new ResumeReader().ReadAsync(file, CancellationToken.None);
            string extracted = result is SourceText read ? read.Text.Trim() : "";
            if (extracted == label)
            {
                matches++;
            }

            Console.WriteLine($"{index} {label == extracted} {label} -> {extracted} " +
                $"[{string.Join(",", plan.Pages[0].Texts.Select(t => t.Face))}]");
            items.Add(new PaperItem([new Paragraph(Ink.Title, label)]));
        }

        await paper.ExportAsync(new CvDocument([new Paragraph(Ink.Name, "CV Care"),
            new Paragraph(Ink.Contact, "github.com/ada · linkedin.com/in/ada · x.com/ada")],
            [new PaperSection("Font samples", false, items)], PaperStyle.Classic with { Points = 16, SocialIcons = true }),
            Path.Combine(folder, "all.pdf"), CancellationToken.None);
        return matches == samples.Length ? 0 : 1;
    }
}
